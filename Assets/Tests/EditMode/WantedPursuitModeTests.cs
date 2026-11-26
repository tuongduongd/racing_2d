using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace RacingGame.Tests
{
    public class WantedPursuitModeTests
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

        private readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_cleanup[i]);
                }
            }
            _cleanup.Clear();
        }

        private T TrackCleanup<T>(T obj) where T : UnityEngine.Object
        {
            _cleanup.Add(obj);
            return obj;
        }

        [Test]
        public void PursuitWaveFactory_ForHeatLevels1To3_ReturnsValidConfigsWithIncreasingPoliceCountsAndZeroNulls()
        {
            PursuitWaveFactory f1 = PursuitWaveFactory.ForHeatLevel(1);
            PursuitWaveFactory f2 = PursuitWaveFactory.ForHeatLevel(2);
            PursuitWaveFactory f3 = PursuitWaveFactory.ForHeatLevel(3);

            Assert.IsNotNull(f1);
            Assert.IsNotNull(f2);
            Assert.IsNotNull(f3);
            Assert.IsInstanceOf<Heat1PatrolFactory>(f1);
            Assert.IsInstanceOf<Heat2InterceptFactory>(f2);
            Assert.IsInstanceOf<Heat3RoadblockFactory>(f3);

            PursuitWaveConfig c1 = f1.CreateWaveConfig();
            PursuitWaveConfig c2 = f2.CreateWaveConfig();
            PursuitWaveConfig c3 = f3.CreateWaveConfig();

            Assert.IsNotNull(c1);
            Assert.IsNotNull(c2);
            Assert.IsNotNull(c3);

            Assert.AreEqual(1, c1.HeatLevel);
            Assert.AreEqual(2, c2.HeatLevel);
            Assert.AreEqual(3, c3.HeatLevel);

            Assert.AreEqual(1, c1.MaxPoliceUnits);
            Assert.AreEqual(2, c2.MaxPoliceUnits);
            Assert.AreEqual(3, c3.MaxPoliceUnits);

            Assert.Greater(c2.PursuitSpeedMultiplier, c1.PursuitSpeedMultiplier);
            Assert.Greater(c3.PursuitSpeedMultiplier, c2.PursuitSpeedMultiplier);
            Assert.Greater(c2.HardBarrierCount, c1.HardBarrierCount);
            Assert.Greater(c3.HardBarrierCount, c2.HardBarrierCount);
            Assert.Greater(c2.InterceptRangeMeters, c1.InterceptRangeMeters);
            Assert.Greater(c3.InterceptRangeMeters, c2.InterceptRangeMeters);

            // Verify PoliceChaseController pools & reuses units (no Destroy/Instantiate churn) and Heat3 spawns extra barriers
            var trackGo = TrackCleanup(new GameObject("FactoryTrack"));
            var playerGo = TrackCleanup(new GameObject("FactoryPlayer"));
            var policeHost = TrackCleanup(new GameObject("FactoryPoliceCtrl"));
            var obsHost = TrackCleanup(new GameObject("FactoryObstacles"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            var playerDriver = playerGo.AddComponent<PlayerDriver>();
            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);
            playerCar.Initialize(playerDriver, wp0, Mathf.Atan2(dir0.y, dir0.x), track);

            var policeCtrl = policeHost.AddComponent<PoliceChaseController>();
            var obsSystem = obsHost.AddComponent<TrackObstacleSystem>();
            obsSystem.EnableObstacles = true;

            f1.ConfigurePursuitGroup(policeCtrl, playerCar, track, obsSystem);
            Assert.AreEqual(1, policeCtrl.ActivePoliceUnitCount);
            Car firstUnitRef = policeCtrl.ActivePoliceCars[0];
            Assert.IsNotNull(firstUnitRef);

            f2.ConfigurePursuitGroup(policeCtrl, playerCar, track, obsSystem);
            Assert.AreEqual(2, policeCtrl.ActivePoliceUnitCount);
            Assert.AreSame(firstUnitRef, policeCtrl.ActivePoliceCars[0], "Pooled unit 0 must be reused without recreation.");
            Car secondUnitRef = policeCtrl.ActivePoliceCars[1];
            Assert.IsNotNull(secondUnitRef);

            int barriersBeforeHeat3 = obsSystem.Obstacles.Count;
            f3.ConfigurePursuitGroup(policeCtrl, playerCar, track, obsSystem);
            Assert.AreEqual(3, policeCtrl.ActivePoliceUnitCount);
            Assert.AreSame(firstUnitRef, policeCtrl.ActivePoliceCars[0]);
            Assert.AreSame(secondUnitRef, policeCtrl.ActivePoliceCars[1]);
            Assert.Greater(obsSystem.Obstacles.Count, barriersBeforeHeat3,
                "Heat3RoadblockFactory should add roadblock barriers via TrackObstacleSystem.");

            // Scaling back to Heat 1 deactivates pooled units without destroying them
            f1.ConfigurePursuitGroup(policeCtrl, playerCar, track, obsSystem);
            Assert.AreEqual(1, policeCtrl.ActivePoliceUnitCount);
            Assert.IsTrue(firstUnitRef.gameObject.activeSelf);
            Assert.IsFalse(secondUnitRef.gameObject.activeSelf);
            Assert.AreEqual(3, policeCtrl.PooledPoliceCars.Count);
        }

        [Test]
        public void WantedPursuitModeRule_EscalatesWantedLevelFrom1To2To3ByDistance_AndFiresWantedLevelChangedEvent()
        {
            var trackGo = TrackCleanup(new GameObject("EscTrack"));
            var playerGo = TrackCleanup(new GameObject("EscPlayer"));
            var policeHost = TrackCleanup(new GameObject("EscPoliceCtrl"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            var playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());
            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);
            playerCar.Initialize(playerDriver, wp0, Mathf.Atan2(dir0.y, dir0.x), track);

            var policeCtrl = policeHost.AddComponent<PoliceChaseController>();

            var rule = new WantedPursuitModeRule();
            rule.BindPoliceController(policeCtrl);
            rule.Initialize(null, track, playerCar);

            var levelHistory = new List<int>();
            rule.WantedLevelChanged += lvl => levelHistory.Add(lvl);

            Assert.AreEqual(1, rule.WantedLevel);
            Assert.AreEqual(1, policeCtrl.ActivePoliceUnitCount);

            // Simulate driving 460m -> still Heat 1
            playerCar.Physics.SetVelocity(dir0 * 46f);
            for (int i = 0; i < 200; i++) // 200 * 0.05s * 46 m/s = 460m
            {
                rule.Tick(0.05f);
            }
            Assert.AreEqual(460f, rule.DistanceSurvivedMeters, 1.0f);
            Assert.AreEqual(1, rule.WantedLevel);
            Assert.AreEqual(0, levelHistory.Count);

            // Kicking a police car adds +150m wanted points -> 460 + 150 = 610m >= 600m => escalates to 2★
            rule.RecordPoliceKick();
            Assert.AreEqual(1, rule.PoliceKicksCount);
            Assert.AreEqual(2, rule.WantedLevel);
            Assert.AreEqual(2, policeCtrl.ActivePoliceUnitCount);
            CollectionAssert.AreEqual(new[] { 2 }, levelHistory);

            // Advance another 800m (total distance 1260m + 150m bonus = 1410m >= 1400m) => escalates to 3★
            playerCar.Physics.SetVelocity(dir0 * 40f);
            for (int i = 0; i < 400; i++) // 400 * 0.05s * 40 m/s = 800m
            {
                rule.Tick(0.05f);
            }
            Assert.AreEqual(3, rule.WantedLevel);
            Assert.AreEqual(3, rule.MaxWantedLevelReached);
            Assert.AreEqual(3, policeCtrl.ActivePoliceUnitCount);
            CollectionAssert.AreEqual(new[] { 2, 3 }, levelHistory);
        }

        [Test]
        public void WantedPursuitModeRule_BustedMechanism_FillsBustProgressOver3SecondsWhenPinned_AndDecaysToZeroWhenPlayerEscapes()
        {
            var trackGo = TrackCleanup(new GameObject("BustTrack"));
            var playerGo = TrackCleanup(new GameObject("BustPlayer"));
            var policeHost = TrackCleanup(new GameObject("BustPoliceCtrl"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            var playerDriver = playerGo.AddComponent<PlayerDriver>();
            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);
            float heading0 = Mathf.Atan2(dir0.y, dir0.x);
            playerCar.Initialize(playerDriver, wp0, heading0, track);

            var policeCtrl = policeHost.AddComponent<PoliceChaseController>();
            var rule = new WantedPursuitModeRule();
            rule.BindPoliceController(policeCtrl);
            rule.Initialize(null, track, playerCar);

            var bustUpdates = new List<float>();
            var endedResults = new List<PursuitResult>();
            rule.BustProgressChanged += p => bustUpdates.Add(p);
            rule.PursuitEnded += res => endedResults.Add(res);

            Car cop0 = policeCtrl.ActivePoliceCars[0];
            Assert.IsNotNull(cop0);

            // Phase 1: Police pins player within 3.5m (<= 6.5m) while player speed is 6 m/s (<= 12 m/s) for 1.5s
            playerCar.Physics.SetPosition(wp0);
            playerCar.Physics.SetVelocity(dir0 * 6f);
            cop0.Physics.SetPosition(wp0 - dir0 * 3.5f);

            const float dt = 0.02f;
            for (int step = 0; step < 75; step++) // 1.5s
            {
                rule.Tick(dt);
            }

            Assert.AreEqual(0.5f, rule.BustProgress, 0.02f, "BustProgress should reach ~50% after 1.5s pinned.");
            Assert.IsFalse(rule.IsPlayerBusted);
            Assert.IsFalse(rule.IsRaceEnded);
            Assert.Greater(bustUpdates.Count, 0);

            // Phase 2: Player bursts away (> 12 m/s and > 6.5m away) -> BustProgress decays to 0
            playerCar.Physics.SetVelocity(dir0 * 24f);
            cop0.Physics.SetPosition(wp0 - dir0 * 25f);
            for (int step = 0; step < 80; step++) // 1.6s
            {
                rule.Tick(dt);
            }

            Assert.AreEqual(0f, rule.BustProgress, 0.001f, "Escaping police must decay BustProgress back to 0.");
            Assert.IsFalse(rule.IsPlayerBusted);
            Assert.IsFalse(rule.IsRaceEnded);
            Assert.AreEqual(0, endedResults.Count);

            // Phase 3: Police closes back to 3.0m and pins player at 5 m/s continuously for 3.0s -> BUSTED
            playerCar.Physics.SetVelocity(dir0 * 5f);
            cop0.Physics.SetPosition(wp0 - dir0 * 3.0f);
            for (int step = 0; step < 150; step++) // 3.0s
            {
                rule.Tick(dt);
            }

            Assert.AreEqual(1.0f, rule.BustProgress, 0.001f);
            Assert.IsTrue(rule.IsPlayerBusted);
            Assert.IsTrue(rule.IsRaceEnded);
            Assert.IsFalse(rule.IsPlayerVictory);
            Assert.AreEqual(1, endedResults.Count);
            Assert.IsTrue(endedResults[0].IsBusted);
            Assert.Greater(endedResults[0].SurvivalTimeSeconds, 4.5f);
        }

        [Test]
        public void WantedPursuitModeRule_CalculatesRewardMoney_AndPersistsToJsonViaCarUpgradeSystem()
        {
            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            const string savePath = "memory://wanted_pursuit_save.json";

            var upgrades = new CarUpgradeSystem(storage, codec, savePath, VehicleStats.Default);
            int startingMoney = upgrades.Money; // 200

            var trackGo = TrackCleanup(new GameObject("RewardTrack"));
            var playerGo = TrackCleanup(new GameObject("RewardPlayer"));
            var policeHost = TrackCleanup(new GameObject("RewardPoliceCtrl"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            var playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerCar.Initialize(playerDriver, track.GetWaypoint(0), 0f, track);

            var policeCtrl = policeHost.AddComponent<PoliceChaseController>();
            var rule = new WantedPursuitModeRule();
            rule.BindPoliceController(policeCtrl);
            rule.Initialize(null, track, playerCar);

            rule.AddSurvivedDistance(1600f); // escalates to 3★
            rule.RecordPoliceKick();
            rule.RecordPoliceKick();

            Assert.AreEqual(3, rule.MaxWantedLevelReached);
            Assert.AreEqual(2, rule.PoliceKicksCount);

            // Formula: (round(1600 * 0.25) + 3 * 150 + 2 * 75) * Clamp(mult, 1f, 3f) = (400 + 450 + 150) * mult
            Assert.AreEqual(1000, rule.CalculateRewardMoney(0.2f), "Multiplier below 1f must clamp to 1f.");
            Assert.AreEqual(1500, rule.CalculateRewardMoney(1.5f));
            Assert.AreEqual(3000, rule.CalculateRewardMoney(5.0f), "Multiplier above 3f must clamp to 3f.");

            int awarded = rule.AwardAndSaveReward(upgrades, 1.5f);
            Assert.AreEqual(1500, awarded);
            Assert.AreEqual(startingMoney + 1500, upgrades.Money);

            var reloaded = new CarUpgradeSystem(storage, codec, savePath, VehicleStats.Default);
            Assert.IsTrue(reloaded.LoadStrict());
            Assert.AreEqual(startingMoney + 1500, reloaded.Money);
        }

        [Test]
        public void ObserverEvents_SubscribeAndUnsubscribe_FiresZeroExceptionsAndZeroInvocationsAfterUnsubscribe()
        {
            var trackGo = TrackCleanup(new GameObject("ObsTrack"));
            var playerGo = TrackCleanup(new GameObject("ObsPlayer"));
            var policeHost = TrackCleanup(new GameObject("ObsPoliceCtrl"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            var playerDriver = playerGo.AddComponent<PlayerDriver>();
            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);
            playerCar.Initialize(playerDriver, wp0, Mathf.Atan2(dir0.y, dir0.x), track);

            var policeCtrl = policeHost.AddComponent<PoliceChaseController>();
            var rule = new WantedPursuitModeRule();
            rule.BindPoliceController(policeCtrl);
            rule.Initialize(null, track, playerCar);

            int engagedCalls = 0;
            int wantedCalls = 0;
            int bustCalls = 0;
            int endedCalls = 0;

            Action<Car> onEngaged = _ => engagedCalls++;
            Action<int> onWanted = _ => wantedCalls++;
            Action<float> onBust = _ => bustCalls++;
            Action<PursuitResult> onEnded = _ => endedCalls++;

            policeCtrl.PoliceEngaged += onEngaged;
            rule.WantedLevelChanged += onWanted;
            rule.BustProgressChanged += onBust;
            rule.PursuitEnded += onEnded;

            policeCtrl.PoliceEngaged -= onEngaged;
            rule.WantedLevelChanged -= onWanted;
            rule.BustProgressChanged -= onBust;
            rule.PursuitEnded -= onEnded;

            Assert.DoesNotThrow(() =>
            {
                policeCtrl.ResetPoliceOnGrid(playerCar, track);
                rule.AddSurvivedDistance(1500f); // triggers WantedLevelChanged (1->3)

                Car cop0 = policeCtrl.ActivePoliceCars[0];
                playerCar.Physics.SetPosition(wp0);
                playerCar.Physics.SetVelocity(dir0 * 4f);
                cop0.Physics.SetPosition(wp0 - dir0 * 2.5f);
                for (int step = 0; step < 160; step++)
                {
                    policeCtrl.TickPursuit(0.02f);
                    rule.Tick(0.02f);
                }
            });

            Assert.IsTrue(rule.IsPlayerBusted);
            Assert.AreEqual(0, engagedCalls);
            Assert.AreEqual(0, wantedCalls);
            Assert.AreEqual(0, bustCalls);
            Assert.AreEqual(0, endedCalls);
        }

        [Test]
        public void GameManager_ThinDelegation_SwitchesBetweenClassicRaceAndWantedPursuitAndAwardsPersistedReward()
        {
            var host = TrackCleanup(new GameObject("GMModeHost"));
            var trackGo = TrackCleanup(new GameObject("GMModeTrack"));
            var playerGo = TrackCleanup(new GameObject("GMModePlayer"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            var playerDriver = playerGo.AddComponent<PlayerDriver>();
            var fakeInput = new FakeInputProvider { Current = new VehicleInput(1f, 0f, 0f) };
            playerDriver.SetInputProvider(fakeInput);

            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            const string savePath = "memory://gm_wanted_save.json";
            var upgrades = new CarUpgradeSystem(storage, codec, savePath, VehicleStats.Default);

            var gm = host.AddComponent<GameManager>();
            var policeCtrl = host.AddComponent<PoliceChaseController>();

            SetPrivateField(gm, "track", track);
            SetPrivateField(gm, "playerCar", playerCar);
            SetPrivateField(gm, "playerDriver", playerDriver);
            SetPrivateField(gm, "policeController", policeCtrl);
            SetPrivateField(gm, "aiOpponentCount", 0);
            gm.ConfigureServices(storage: storage, jsonCodec: codec, inputProvider: fakeInput, upgradeSystem: upgrades);
            InvokePrivateMethod(gm, "SpawnOrSyncOpponents");

            // Default mode preserves ClassicRace strategy
            Assert.AreEqual(GameModeType.ClassicRace, gm.SelectedMode);
            Assert.IsInstanceOf<ClassicRaceModeRule>(gm.ActiveModeRule);
            Assert.IsFalse(gm.RecoverPlayerToTrack(true));

            // Switch to WantedPursuit via SetGameMode
            gm.SetGameMode(GameModeType.WantedPursuit);
            Assert.AreEqual(GameModeType.WantedPursuit, gm.SelectedMode);
            Assert.IsInstanceOf<WantedPursuitModeRule>(gm.ActiveModeRule);

            var wantedRule = (WantedPursuitModeRule)gm.ActiveModeRule;
            gm.StartRace();
            gm.TransitionTo(GameFlowState.Racing);

            wantedRule.AddSurvivedDistance(700f); // Escalate to Heat 2 -> 2 police cars synced to GameManager
            Assert.AreEqual(2, wantedRule.WantedLevel);
            Assert.AreEqual(2, policeCtrl.ActivePoliceUnitCount);

            // Pin player within bust range (cop0 at 4.5m <= 6.5m; cop1 held back at 12m)
            // until busted inside GameManager.StepRaceSimulation
            Car cop0 = policeCtrl.ActivePoliceCars[0];
            Car cop1 = policeCtrl.ActivePoliceCars[1];
            fakeInput.Current = new VehicleInput(0f, 1f, 0f);
            for (int step = 0; step < 165; step++)
            {
                Vector2 pPos = playerCar.Physics.Position;
                Vector2 pDir = playerCar.Physics.Forward;
                playerCar.Physics.SetVelocity(pDir * 2f);
                cop0.Physics.SetPosition(pPos - pDir * 4.5f);
                cop0.Physics.SetVelocity(pDir * 2f);
                cop1.Physics.SetPosition(pPos - pDir * 12.0f);
                cop1.Physics.SetVelocity(pDir * 2f);
                gm.StepRaceSimulation(0.02f);
                if (gm.IsPlayerFinished())
                {
                    break;
                }
            }

            Assert.IsTrue(gm.IsPlayerFinished(), "GameManager.IsPlayerFinished must delegate to WantedPursuitModeRule.");
            gm.TransitionTo(GameFlowState.Finished);
            Assert.Greater(gm.LastPrizeEarned, 0);

            var reloaded = new CarUpgradeSystem(storage, codec, savePath, VehicleStats.Default);
            Assert.IsTrue(reloaded.LoadStrict());
            Assert.AreEqual(200 + gm.LastPrizeEarned, reloaded.Money);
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
