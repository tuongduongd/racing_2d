using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace RacingGame.Tests
{
    public class SmartAIOpponentTests
    {
        private sealed class InMemorySaveStorage : ISaveStorage
        {
            private readonly Dictionary<string, string> _files = new Dictionary<string, string>();

            public bool Exists(string path) => !string.IsNullOrEmpty(path) && _files.ContainsKey(path);

            public string ReadAllText(string path)
            {
                if (!_files.TryGetValue(path, out string content))
                {
                    throw new FileNotFoundException("Not found in InMemorySaveStorage", path);
                }
                return content;
            }

            public void WriteAllText(string path, string content) => _files[path] = content;

            public void Delete(string path)
            {
                if (!string.IsNullOrEmpty(path)) _files.Remove(path);
            }
        }

        private sealed class FakeInputProvider : IInputProvider
        {
            public VehicleInput Current;
            public VehicleInput ReadInput() => Current;
            public bool WasPausePressed() => false;
            public bool WasRestartPressed() => false;
            public bool WasRecoverPressed() => false;
            public bool WasMutePressed() => false;
            public void ResetState() => Current = default;
        }

        private readonly List<Object> _cleanup = new List<Object>();
        private bool _hadSavedDifficulty;
        private int _prevSavedDifficulty;

        [SetUp]
        public void SetUp()
        {
            _hadSavedDifficulty = PlayerPrefs.HasKey(GameManager.SelectedDifficultyPrefKey);
            _prevSavedDifficulty = PlayerPrefs.GetInt(GameManager.SelectedDifficultyPrefKey, (int)DifficultyLevel.Normal);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null)
                {
                    Object.DestroyImmediate(_cleanup[i]);
                }
            }
            _cleanup.Clear();

            if (_hadSavedDifficulty)
            {
                PlayerPrefs.SetInt(GameManager.SelectedDifficultyPrefKey, _prevSavedDifficulty);
            }
            else
            {
                PlayerPrefs.DeleteKey(GameManager.SelectedDifficultyPrefKey);
            }
            PlayerPrefs.Save();
        }

        private T TrackCleanup<T>(T obj) where T : Object
        {
            if (obj != null) _cleanup.Add(obj);
            return obj;
        }

        [Test]
        public void AIProfiles_HardNormalEasy_HaveAscendingTacticalAndSpeedParameters()
        {
            AIProfile easy = TrackCleanup(AIProfile.CreateDefault(DifficultyLevel.Easy));
            AIProfile normal = TrackCleanup(AIProfile.CreateDefault(DifficultyLevel.Normal));
            AIProfile hard = TrackCleanup(AIProfile.CreateDefault(DifficultyLevel.Hard));

            Assert.Greater(normal.TopSpeedFactor, easy.TopSpeedFactor);
            Assert.Greater(hard.TopSpeedFactor, normal.TopSpeedFactor);

            Assert.Greater(normal.MinCornerSpeed, easy.MinCornerSpeed);
            Assert.Greater(hard.MinCornerSpeed, normal.MinCornerSpeed);

            Assert.Greater(normal.DefensiveBlockStrength, easy.DefensiveBlockStrength);
            Assert.Greater(hard.DefensiveBlockStrength, normal.DefensiveBlockStrength);

            Assert.Greater(normal.CombatAggression, easy.CombatAggression);
            Assert.Greater(hard.CombatAggression, normal.CombatAggression);

            Assert.Greater(normal.RubberBandStrength, easy.RubberBandStrength);
            Assert.Greater(hard.RubberBandStrength, normal.RubberBandStrength);

            Assert.Greater(normal.DraftBoostFactor, easy.DraftBoostFactor);
            Assert.Greater(hard.DraftBoostFactor, normal.DraftBoostFactor);

            Assert.Greater(normal.ObstacleAwareness, easy.ObstacleAwareness);
            Assert.Greater(hard.ObstacleAwareness, normal.ObstacleAwareness);

            Assert.Greater(normal.VehicleSpeedScale, easy.VehicleSpeedScale);
            Assert.Greater(hard.VehicleSpeedScale, normal.VehicleSpeedScale);

            Assert.Greater(normal.VehicleAccelScale, easy.VehicleAccelScale);
            Assert.Greater(hard.VehicleAccelScale, normal.VehicleAccelScale);

            Assert.Greater(normal.VehicleHandlingScale, easy.VehicleHandlingScale);
            Assert.Greater(hard.VehicleHandlingScale, normal.VehicleHandlingScale);
        }

        [Test]
        public void GameManager_ApplyPlayerUpgrades_ScalesHardAIRivalsToStayCompetitiveWithUpgradedPlayer()
        {
            var host = TrackCleanup(new GameObject("SmartScaleGM"));
            var trackGo = TrackCleanup(new GameObject("SmartScaleTrack"));
            var playerGo = TrackCleanup(new GameObject("SmartScalePlayer"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            PlayerDriver playerDriver = playerGo.AddComponent<PlayerDriver>();
            var fakeInput = new FakeInputProvider();
            playerDriver.SetInputProvider(fakeInput);

            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            var upgrades = new CarUpgradeSystem(storage, codec, "memory://smart_scale_save.json", VehicleStats.Default);
            upgrades.AddMoney(5000);
            upgrades.BuyUpgrade(UpgradeType.Engine);
            upgrades.BuyUpgrade(UpgradeType.Engine);
            upgrades.BuyUpgrade(UpgradeType.Grip);

            GameManager gm = host.AddComponent<GameManager>();
            SetPrivateField(gm, "track", track);
            SetPrivateField(gm, "playerCar", playerCar);
            SetPrivateField(gm, "playerDriver", playerDriver);
            SetPrivateField(gm, "aiOpponentCount", 4);
            gm.ConfigureServices(storage: storage, jsonCodec: codec, inputProvider: fakeInput, upgradeSystem: upgrades);
            InvokePrivateMethod(gm, "SpawnOrSyncOpponents");
            gm.SetDifficulty(DifficultyLevel.Hard);
            gm.ApplyPlayerUpgrades();
            gm.ResetRaceGrid();

            int checkedAi = 0;
            for (int i = 0; i < gm.AllCars.Count; i++)
            {
                Car c = gm.AllCars[i];
                if (c != null && !c.IsPlayer && c.Driver is AIRacerDriver)
                {
                    checkedAi++;
                    Assert.GreaterOrEqual(c.Physics.MaxSpeed, playerCar.Physics.MaxSpeed,
                        $"Hard AI '{c.RacerName}' MaxSpeed should scale above upgraded player MaxSpeed.");
                    Assert.GreaterOrEqual(c.Physics.EnginePower, playerCar.Physics.EnginePower,
                        $"Hard AI '{c.RacerName}' EnginePower should scale above upgraded player EnginePower.");
                }
            }

            Assert.AreEqual(4, checkedAi);
        }

        [Test]
        public void AIRacerDriver_DefensiveBlocking_ShiftsLaterallyTowardApproachingPlayerFromBehind()
        {
            var trackGo = TrackCleanup(new GameObject("BlockTrack"));
            var soloGo = TrackCleanup(new GameObject("SoloAI"));
            var defendGo = TrackCleanup(new GameObject("DefendAI"));
            var playerGo = TrackCleanup(new GameObject("ApproachingPlayer"));
            AIProfile hardProfile = TrackCleanup(AIProfile.CreateDefault(DifficultyLevel.Hard));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();

            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);
            Vector2 right0 = new Vector2(dir0.y, -dir0.x);
            float heading0 = Mathf.Atan2(dir0.y, dir0.x);

            Car soloCar = soloGo.AddComponent<Car>();
            AIRacerDriver soloAi = soloGo.AddComponent<AIRacerDriver>();
            soloAi.Configure("Solo", hardProfile, 0f, 0f, 101);
            soloCar.Initialize(soloAi, wp0 + dir0 * 30f, heading0, track);

            Car playerCar = playerGo.AddComponent<Car>();
            PlayerDriver playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());
            playerCar.Initialize(playerDriver, wp0 + dir0 * 20f + right0 * 3.0f, heading0, track);

            Car defendCar = defendGo.AddComponent<Car>();
            AIRacerDriver defendAi = defendGo.AddComponent<AIRacerDriver>();
            defendAi.Configure("Defender", hardProfile, 0f, 0f, 101);
            defendAi.SetTargetPlayer(playerCar);
            defendCar.Initialize(defendAi, wp0 + dir0 * 30f, heading0, track);

            const float dt = 0.02f;
            for (int step = 0; step < 70; step++)
            {
                soloCar.Physics.SetVelocity(dir0 * 25f);
                defendCar.Physics.SetVelocity(dir0 * 25f);
                playerCar.Physics.SetPosition(defendCar.Physics.Position - dir0 * 10f + right0 * 3.0f);
                playerCar.Physics.SetVelocity(dir0 * 32f);
                playerCar.StepPhysics(dt, track);

                soloCar.StepPhysics(dt, track);
                defendCar.StepPhysics(dt, track);
            }

            Assert.Greater(defendCar.LateralOffset, soloCar.LateralOffset + 0.25f,
                $"Hard AI ({defendCar.LateralOffset:F2}m) should shift laterally toward approaching player at +3.0m compared to solo AI ({soloCar.LateralOffset:F2}m).");
        }

        [Test]
        public void AIRacerDriver_ObstacleAvoidance_SteersAroundSolidRoadBarrier()
        {
            var trackGo = TrackCleanup(new GameObject("ObsAvoidTrack"));
            var clearGo = TrackCleanup(new GameObject("ClearRoadAI"));
            var avoidGo = TrackCleanup(new GameObject("ObstacleAvoidAI"));
            var obsGo = TrackCleanup(new GameObject("ObsSystemHost"));
            AIProfile hardProfile = TrackCleanup(AIProfile.CreateDefault(DifficultyLevel.Hard));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);
            float heading0 = Mathf.Atan2(dir0.y, dir0.x);

            TrackObstacleSystem obsSystem = obsGo.AddComponent<TrackObstacleSystem>();

            Car clearCar = clearGo.AddComponent<Car>();
            AIRacerDriver clearAi = clearGo.AddComponent<AIRacerDriver>();
            clearAi.Configure("Clear", hardProfile, 0f, 0f, 77);
            clearCar.Initialize(clearAi, wp0 + dir0 * 10f, heading0, track);

            Car avoidCar = avoidGo.AddComponent<Car>();
            AIRacerDriver avoidAi = avoidGo.AddComponent<AIRacerDriver>();
            avoidAi.Configure("Avoider", hardProfile, 0f, 0f, 77);
            avoidCar.Initialize(avoidAi, wp0 + dir0 * 10f, heading0, track);
            avoidAi.SetObstacleSystem(obsSystem);

            obsSystem.AddManualObstacle(ObstacleKind.RoadBarrier, avoidCar.TrackDistance + 16f, 0f, 1.8f);

            const float dt = 0.02f;
            for (int step = 0; step < 70; step++)
            {
                clearCar.StepPhysics(dt, track);
                avoidCar.StepPhysics(dt, track);
            }

            Assert.Greater(Mathf.Abs(avoidCar.LateralOffset), Mathf.Abs(clearCar.LateralOffset) + 0.5f,
                $"AI with ObstacleSystem ({avoidCar.LateralOffset:F2}m) must steer laterally around the center barrier vs clear AI ({clearCar.LateralOffset:F2}m).");
        }

        [Test]
        public void AIRacerDriver_CombatKickAndCatchUp_KicksAlongsidePlayerAndPushesFasterWhenTrailing()
        {
            var trackGo = TrackCleanup(new GameObject("CombatCatchupTrack"));
            var playerGo = TrackCleanup(new GameObject("CombatPlayer"));
            var kickAiGo = TrackCleanup(new GameObject("KickAI"));
            var trailAiGo = TrackCleanup(new GameObject("TrailAI"));
            var soloAiGo = TrackCleanup(new GameObject("SoloPaceAI"));
            AIProfile hardProfile = TrackCleanup(AIProfile.CreateDefault(DifficultyLevel.Hard));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);
            Vector2 right0 = new Vector2(dir0.y, -dir0.x);
            float heading0 = Mathf.Atan2(dir0.y, dir0.x);

            // Part A: Tactical kick when player is alongside within reach
            Car playerCar = playerGo.AddComponent<Car>();
            PlayerDriver playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());
            playerCar.Initialize(playerDriver, wp0 + dir0 * 30f + right0 * 1.8f, heading0, track);

            Car kickCar = kickAiGo.AddComponent<Car>();
            kickCar.ConfigureIdentity(false, Color.green);
            AIRacerDriver kickAi = kickAiGo.AddComponent<AIRacerDriver>();
            kickAi.Configure("Fighter", hardProfile, 0f, 0f, 55);
            kickAi.SetTargetPlayer(playerCar);
            kickCar.Initialize(kickAi, wp0 + dir0 * 28.5f, heading0, track);
            kickCar.Physics.SetVelocity(dir0 * 20f);

            VehicleInput combatInput = kickAi.DecideInput(kickCar, track);
            Assert.IsTrue(combatInput.kick, "Hard AI should throw a tactical kick when the player rides alongside within reach.");

            // Part B: Trailing Hard AI catches up faster than an identical solo AI
            Car soloCar = soloAiGo.AddComponent<Car>();
            soloCar.ConfigureIdentity(false, Color.blue);
            AIRacerDriver soloAi = soloAiGo.AddComponent<AIRacerDriver>();
            soloAi.Configure("SoloPace", hardProfile, 0f, 0f, 88);
            soloCar.Initialize(soloAi, wp0 + dir0 * 10f, heading0, track);

            Car trailCar = trailAiGo.AddComponent<Car>();
            trailCar.ConfigureIdentity(false, Color.yellow);
            AIRacerDriver trailAi = trailAiGo.AddComponent<AIRacerDriver>();
            trailAi.Configure("TrailChaser", hardProfile, 0f, 0f, 88);
            trailAi.SetTargetPlayer(playerCar);
            trailCar.Initialize(trailAi, wp0 + dir0 * 10f, heading0, track);

            const float dt = 0.02f;
            float soloProgress = 0f;
            float trailProgress = 0f;
            for (int step = 0; step < 150; step++)
            {
                float aheadDist = track.WrapDistance(trailCar.TrackDistance + 42f);
                Vector2 aheadPos = track.EvaluateWorldPosition(aheadDist, 0f, out _, out Vector2 aheadTan);
                playerCar.RestoreRuntimeState(aheadPos, aheadTan * 28f, Mathf.Atan2(aheadTan.y, aheadTan.x), track);

                float prevSoloS = soloCar.TrackDistance;
                float prevTrailS = trailCar.TrackDistance;

                soloCar.StepPhysics(dt, track);
                trailCar.StepPhysics(dt, track);

                soloProgress += Mathf.Max(0f, PoliceRacerDriver.SignedTrackDelta(prevSoloS, soloCar.TrackDistance, track.TotalLength));
                trailProgress += Mathf.Max(0f, PoliceRacerDriver.SignedTrackDelta(prevTrailS, trailCar.TrackDistance, track.TotalLength));
            }

            Assert.Greater(trailProgress, soloProgress + 2.0f,
                $"Trailing Hard AI ({trailProgress:F1}m) must push noticeably faster than solo Hard AI ({soloProgress:F1}m).");
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Missing private field '{fieldName}' on {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static void InvokePrivateMethod(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, $"Missing private method '{methodName}' on {target.GetType().Name}.");
            method.Invoke(target, null);
        }
    }
}
