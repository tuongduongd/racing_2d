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
        private bool _hadSavedMode;
        private int _prevSavedMode;
        private bool _hadSavedMap;
        private string _prevSavedMap;
        private bool _hadMuted;
        private int _prevMuted;

        [SetUp]
        public void SetUp()
        {
            _hadSavedMode = PlayerPrefs.HasKey(GameManager.SelectedGameModePrefKey);
            _prevSavedMode = PlayerPrefs.GetInt(GameManager.SelectedGameModePrefKey, (int)GameModeType.ClassicRace);
            _hadSavedMap = PlayerPrefs.HasKey(MapManager.SelectedMapPrefKey);
            _prevSavedMap = PlayerPrefs.GetString(MapManager.SelectedMapPrefKey, string.Empty);
            _hadMuted = PlayerPrefs.HasKey(RaceAudioController.MutePrefKey);
            _prevMuted = PlayerPrefs.GetInt(RaceAudioController.MutePrefKey, 0);
        }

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

            if (_hadSavedMode) PlayerPrefs.SetInt(GameManager.SelectedGameModePrefKey, _prevSavedMode);
            else PlayerPrefs.DeleteKey(GameManager.SelectedGameModePrefKey);

            if (_hadSavedMap) PlayerPrefs.SetString(MapManager.SelectedMapPrefKey, _prevSavedMap);
            else PlayerPrefs.DeleteKey(MapManager.SelectedMapPrefKey);

            if (_hadMuted) PlayerPrefs.SetInt(RaceAudioController.MutePrefKey, _prevMuted);
            else PlayerPrefs.DeleteKey(RaceAudioController.MutePrefKey);

            PlayerPrefs.Save();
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

        [Test]
        public void GameMenuUI_ModeSelector_SwitchesClassicAndWantedPursuit_PersistsPlayerPrefsAndPreservesLobbyContracts()
        {
            PlayerPrefs.DeleteKey(GameManager.SelectedGameModePrefKey);
            PlayerPrefs.Save();

            var host1 = TrackCleanup(new GameObject("ModeLobbyHost1"));
            var host2 = TrackCleanup(new GameObject("ModeLobbyHost2"));

            GameMenuUI menu1 = host1.AddComponent<GameMenuUI>();
            menu1.InitializeStandaloneLobby();
            if (menu1.MenuCanvas != null) TrackCleanup(menu1.MenuCanvas.gameObject);

            Assert.IsNotNull(menu1.OuterQuitButton, "OuterQuitButton contract must remain intact.");
            Assert.AreEqual(4, menu1.SkinCardCount, "SkinCardCount == 4 contract must remain intact.");
            Assert.IsNotNull(menu1.ClassicModeButton);
            Assert.IsNotNull(menu1.WantedPursuitModeButton);
            Assert.AreEqual(GameModeType.ClassicRace, menu1.SelectedGameMode);
            Assert.IsTrue(menu1.IsLapButtonsVisible, "Lap buttons must be visible in ClassicRace.");
            Assert.IsFalse(menu1.IsSurvivalModeBadgeVisible, "Survival badge must be hidden in ClassicRace.");

            // Switch to Wanted Pursuit: saves PlayerPrefs, swaps lap buttons for survival badge, still allows unlocked maps
            menu1.SelectGameModeFromLobby(GameModeType.WantedPursuit);
            Assert.AreEqual(GameModeType.WantedPursuit, menu1.SelectedGameMode);
            Assert.AreEqual((int)GameModeType.WantedPursuit, PlayerPrefs.GetInt(GameManager.SelectedGameModePrefKey, -1));
            Assert.AreEqual(GameModeType.WantedPursuit, GameManager.LoadSavedGameMode());
            Assert.IsFalse(menu1.IsLapButtonsVisible, "Lap buttons must be hidden in WantedPursuit.");
            Assert.IsTrue(menu1.IsSurvivalModeBadgeVisible, "Survival badge must be shown in WantedPursuit.");
            Assert.AreEqual("CHẾ ĐỘ SINH TỒN (∞)", menu1.SurvivalModeBadgeText);

            // Player can still freely select any unlocked map
            Assert.IsTrue(menu1.SelectMapFromLobby("city_morning"));
            Assert.AreEqual("city_morning", menu1.SelectedMap.MapId);

            // Fresh standalone lobby instance restores WantedPursuit from PlayerPrefs("racing2d_game_mode")
            GameMenuUI menu2 = host2.AddComponent<GameMenuUI>();
            menu2.InitializeStandaloneLobby();
            if (menu2.MenuCanvas != null) TrackCleanup(menu2.MenuCanvas.gameObject);
            Assert.AreEqual(GameModeType.WantedPursuit, menu2.SelectedGameMode);
            Assert.IsFalse(menu2.IsLapButtonsVisible);
            Assert.IsTrue(menu2.IsSurvivalModeBadgeVisible);

            // Switch back to ClassicRace
            menu2.SelectGameModeFromLobby(GameModeType.ClassicRace);
            Assert.AreEqual(GameModeType.ClassicRace, menu2.SelectedGameMode);
            Assert.AreEqual((int)GameModeType.ClassicRace, PlayerPrefs.GetInt(GameManager.SelectedGameModePrefKey, -1));
            Assert.IsTrue(menu2.IsLapButtonsVisible);
            Assert.IsFalse(menu2.IsSurvivalModeBadgeVisible);
        }

        [Test]
        public void RaceHUD_WantedPursuitObserverWiring_UpdatesStarsDistanceBustBarResultsAndUnsubscribesCleanly()
        {
            var trackGo = TrackCleanup(new GameObject("HudWantedTrack"));
            var playerGo = TrackCleanup(new GameObject("HudWantedPlayer"));
            var sysGo = TrackCleanup(new GameObject("HudWantedSys"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);

            Car playerCar = playerGo.AddComponent<Car>();
            PlayerDriver playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());
            playerCar.Initialize(playerDriver, wp0, Mathf.Atan2(dir0.y, dir0.x), track);

            GameManager gm = sysGo.AddComponent<GameManager>();
            LapCheckpointManager lapMgr = sysGo.AddComponent<LapCheckpointManager>();
            PoliceChaseController policeCtrl = sysGo.AddComponent<PoliceChaseController>();
            RaceHUD raceHud = sysGo.AddComponent<RaceHUD>();

            SetPrivateField(gm, "track", track);
            SetPrivateField(gm, "playerCar", playerCar);
            SetPrivateField(gm, "playerDriver", playerDriver);
            SetPrivateField(gm, "lapManager", lapMgr);
            SetPrivateField(gm, "policeController", policeCtrl);
            SetPrivateField(gm, "raceHud", raceHud);
            SetPrivateField(gm, "aiOpponentCount", 0);

            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            var upgrades = new CarUpgradeSystem(storage, codec, "memory://hud_wanted.json", VehicleStats.Default);
            gm.ConfigureServices(storage: storage, jsonCodec: codec, upgradeSystem: upgrades);
            InvokePrivateMethod(gm, "SpawnOrSyncOpponents");

            gm.SetGameMode(GameModeType.WantedPursuit);
            lapMgr.Initialize(track, new List<Car>(gm.AllCars), 3);
            raceHud.Bind(gm, playerCar, lapMgr, track);
            if (raceHud.HudCanvas != null) TrackCleanup(raceHud.HudCanvas.gameObject);

            gm.StartRace();
            gm.TransitionTo(GameFlowState.Racing);
            raceHud.RefreshHudImmediate(GameFlowState.Racing);

            Assert.IsTrue(raceHud.IsSubscribed);
            Assert.IsTrue(raceHud.IsWantedHudVisible);
            Assert.AreEqual("★☆☆", raceHud.CurrentWantedStarsText);
            Assert.IsFalse(raceHud.IsBustWarningVisible);
            StringAssert.Contains("m", raceHud.CurrentLapText);

            // PoliceEngaged event updates track state badge directly without IsPlayerInWarningRange polling
            policeCtrl.ResetPoliceOnGrid(playerCar, track);
            raceHud.RefreshHudImmediate(GameFlowState.Racing);
            Assert.AreEqual("Cảnh sát đuổi!", raceHud.CurrentTrackStateText);

            // Escalation 1★ -> 2★ -> 3★ updates stars & triggers tactical flash alert
            var wantedRule = (WantedPursuitModeRule)gm.ActiveModeRule;
            wantedRule.AddSurvivedDistance(700f);
            Assert.AreEqual("★★☆", raceHud.CurrentWantedStarsText);
            Assert.IsTrue(raceHud.IsFlashVisible);
            StringAssert.Contains("TRUY NÃ CẤP 2★", raceHud.CurrentFlashText);

            wantedRule.AddSurvivedDistance(800f);
            Assert.AreEqual("★★★", raceHud.CurrentWantedStarsText);

            // BustProgress > 0 displays flashing bust warning; escaping hides it
            Car cop0 = policeCtrl.ActivePoliceCars[0];
            Vector2 pPos = playerCar.Physics.Position;
            playerCar.Physics.SetVelocity(dir0 * 4f);
            cop0.Physics.SetPosition(pPos - dir0 * 3.0f);
            wantedRule.Tick(0.05f);
            Assert.IsTrue(raceHud.IsBustWarningVisible);
            StringAssert.Contains("ĐANG BỊ BẮT", raceHud.CurrentBustWarningText);

            playerCar.Physics.SetVelocity(dir0 * 24f);
            cop0.Physics.SetPosition(pPos - dir0 * 30f);
            for (int i = 0; i < 10; i++) wantedRule.Tick(0.1f);
            Assert.IsFalse(raceHud.IsBustWarningVisible);

            // Busted -> Finished results panel displays BUSTED telemetry + 3 action buttons
            playerCar.Physics.SetVelocity(dir0 * 3f);
            cop0.Physics.SetPosition(pPos - dir0 * 3.0f);
            for (int i = 0; i < 160 && !wantedRule.IsRaceEnded; i++)
            {
                wantedRule.Tick(0.02f);
            }
            Assert.IsTrue(wantedRule.IsPlayerBusted);

            gm.TransitionTo(GameFlowState.Finished);
            raceHud.RefreshHudImmediate(GameFlowState.Finished);

            Assert.IsTrue(raceHud.IsResultsVisible);
            Assert.AreEqual("BỊ BẮT!", raceHud.CurrentResultsTitleText);
            StringAssert.Contains("xu", raceHud.CurrentPrizeText);
            Assert.IsNotNull(raceHud.ResultsRetryButton);
            Assert.IsNotNull(raceHud.ResultsGarageButton);
            Assert.IsNotNull(raceHud.ResultsMenuButton);

            // Strict Observer unsubscribe check in OnDisable / OnDestroy
            const BindingFlags lifecycleFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            typeof(RaceHUD).GetMethod("OnDisable", lifecycleFlags).Invoke(raceHud, null);
            Assert.IsFalse(raceHud.IsSubscribed);

            typeof(RaceHUD).GetMethod("OnDestroy", lifecycleFlags).Invoke(raceHud, null);
            UnityEngine.Object.DestroyImmediate(raceHud);

            Assert.DoesNotThrow(() =>
            {
                policeCtrl.ResetPoliceOnGrid(playerCar, track);
                wantedRule.Reset();
                wantedRule.AddSurvivedDistance(1500f);
            });
        }

        [Test]
        public void NightStormVfx_And_PoliceSirenAudio_ActivateInWantedPursuitAndStopOnPauseMuteOrClassic()
        {
            var vfxHost = TrackCleanup(new GameObject("NightStormVfxHost"));
            RaceVfxController vfx = vfxHost.AddComponent<RaceVfxController>();
            vfx.Initialize(null);

            Assert.IsNotNull(vfx.NightRainParticleSystem, "RaceVfxController must initialize pooled night rain ParticleSystem.");
            Assert.IsFalse(vfx.IsNightStormActive);

            vfx.SetNightStormActive(true);
            vfx.UpdateFrameEffects(0.02f, 0.8f, false, true, Vector3.zero);
            Assert.IsTrue(vfx.IsNightStormActive);
            Assert.Greater(vfx.NightRainParticleSystem.emission.rateOverTime.constant, 0f);

            // ClassicRace disables night storm rain cleanly
            vfx.SetNightStormActive(false);
            vfx.UpdateFrameEffects(0.02f, 0.8f, false, true, Vector3.zero);
            Assert.IsFalse(vfx.IsNightStormActive);
            Assert.AreEqual(0f, vfx.NightRainParticleSystem.emission.rateOverTime.constant, 0.001f);

            // PoliceSirenLoop procedural audio lifecycle via GameManager
            var trackGo = TrackCleanup(new GameObject("SirenTrack"));
            var playerGo = TrackCleanup(new GameObject("SirenPlayer"));
            var gmHost = TrackCleanup(new GameObject("SirenGM"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            PlayerDriver playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());

            GameManager gm = gmHost.AddComponent<GameManager>();
            PoliceChaseController policeCtrl = gmHost.AddComponent<PoliceChaseController>();
            gmHost.AddComponent<AudioListener>();
            RaceAudioController audio = gmHost.AddComponent<RaceAudioController>();
            InvokePrivateMethod(audio, "Awake");
            audio.SetMuted(false);

            Assert.IsNotNull(audio.PoliceSirenClip, "RaceAudioController must synthesize PoliceSirenLoop clip.");
            Assert.AreEqual("PoliceSirenLoop", audio.PoliceSirenClip.name);

            SetPrivateField(gm, "track", track);
            SetPrivateField(gm, "playerCar", playerCar);
            SetPrivateField(gm, "playerDriver", playerDriver);
            SetPrivateField(gm, "policeController", policeCtrl);
            SetPrivateField(gm, "audioController", audio);
            SetPrivateField(gm, "aiOpponentCount", 0);
            InvokePrivateMethod(gm, "SpawnOrSyncOpponents");
            InvokePrivateMethod(gm, "BindSystemEvents");

            gm.SetGameMode(GameModeType.WantedPursuit);
            gm.StartRace();
            gm.TransitionTo(GameFlowState.Racing);

            // PoliceEngaged triggers siren while Racing
            policeCtrl.ResetPoliceOnGrid(playerCar, track);
            Assert.IsTrue(audio.IsPoliceSirenRequested);

            // Pause immediately silences siren
            gm.PauseGame();
            Assert.IsFalse(audio.IsPoliceSirenRequested);
            Assert.IsFalse(audio.IsPoliceSirenPlaying);

            // Resume & re-engage -> Mute immediately silences siren
            gm.ResumeGame();
            policeCtrl.ResetPoliceOnGrid(playerCar, track);
            Assert.IsTrue(audio.IsPoliceSirenRequested);

            audio.ToggleMute();
            Assert.IsTrue(audio.IsMuted);
            Assert.IsFalse(audio.IsPoliceSirenRequested);
            Assert.IsFalse(audio.IsPoliceSirenPlaying);

            // Unmute, re-engage, then finish race -> siren stops
            audio.SetMuted(false);
            policeCtrl.ResetPoliceOnGrid(playerCar, track);
            Assert.IsTrue(audio.IsPoliceSirenRequested);

            gm.TransitionTo(GameFlowState.Finished);
            Assert.IsFalse(audio.IsPoliceSirenRequested);
            Assert.IsFalse(audio.IsPoliceSirenPlaying);
        }

        [Test]
        public void OpponentAndPolice_CornerNavigation_SmoothRenderDistanceNeverFreezesOrTeleportsAcrossSharpCorners()
        {
            var trackGo = TrackCleanup(new GameObject("CornerSmoothTrack"));
            var aiGo = TrackCleanup(new GameObject("CornerSmoothAI"));
            var copGo = TrackCleanup(new GameObject("CornerSmoothCop"));

            TrackDefinition cityDef = TrackDefinition.CreateCityDistrictPreset(null);
            try
            {
                WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
                track.ApplyTrackDefinition(cityDef);

                Vector2 wp0 = track.GetWaypoint(0);
                Vector2 dir0 = track.GetTrackDirection(0);
                Vector2 right0 = new Vector2(dir0.y, -dir0.x);
                float heading0 = Mathf.Atan2(dir0.y, dir0.x);

                Car aiCar = aiGo.AddComponent<Car>();
                AIRacerDriver aiDriver = aiGo.AddComponent<AIRacerDriver>();
                aiCar.Initialize(aiDriver, wp0 + right0 * 4.5f, heading0, track);

                Car copCar = copGo.AddComponent<Car>();
                PoliceRacerDriver copDriver = copGo.AddComponent<PoliceRacerDriver>();
                copDriver.ConfigurePolice(null, "COP-CORNER");
                copCar.Initialize(copDriver, wp0 - right0 * 4.5f, heading0, track);

                const float dt = 0.02f;
                float prevAiS = aiCar.GetSmoothRenderTrackDistance(1f, track);
                float prevAiLat = aiCar.GetSmoothRenderLateralOffset(1f);
                float prevCopS = copCar.GetSmoothRenderTrackDistance(1f, track);
                float prevCopLat = copCar.GetSmoothRenderLateralOffset(1f);

                int aiCheckedSteps = 0;
                int copCheckedSteps = 0;
                float maxAiStepS = 0f;
                float maxCopStepS = 0f;
                float minAiStepS = float.MaxValue;
                float minCopStepS = float.MaxValue;

                for (int step = 0; step < 350; step++)
                {
                    aiCar.StepPhysics(dt, track);
                    copCar.StepPhysics(dt, track);

                    float currAiS = aiCar.GetSmoothRenderTrackDistance(1f, track);
                    float currAiLat = aiCar.GetSmoothRenderLateralOffset(1f);
                    float currCopS = copCar.GetSmoothRenderTrackDistance(1f, track);
                    float currCopLat = copCar.GetSmoothRenderLateralOffset(1f);

                    float dAiS = PoliceRacerDriver.SignedTrackDelta(prevAiS, currAiS, track.TotalLength);
                    float dAiLat = Mathf.Abs(currAiLat - prevAiLat);
                    float dCopS = PoliceRacerDriver.SignedTrackDelta(prevCopS, currCopS, track.TotalLength);
                    float dCopLat = Mathf.Abs(currCopLat - prevCopLat);

                    if (step > 40 && aiCar.Physics.Speed > 10f)
                    {
                        aiCheckedSteps++;
                        maxAiStepS = Mathf.Max(maxAiStepS, dAiS);
                        minAiStepS = Mathf.Min(minAiStepS, dAiS);
                        Assert.Less(dAiS, 2.2f, $"AI render track distance teleported by {dAiS:F2}m at step {step}.");
                        Assert.Greater(dAiS, 0.05f, $"AI render track distance froze ({dAiS:F3}m) while moving at {aiCar.Physics.Speed:F1}m/s at step {step}.");
                        Assert.Less(dAiLat, 1.2f, $"AI render lateral jumped by {dAiLat:F2}m at step {step}.");
                    }

                    if (step > 40 && copCar.Physics.Speed > 10f)
                    {
                        copCheckedSteps++;
                        maxCopStepS = Mathf.Max(maxCopStepS, dCopS);
                        minCopStepS = Mathf.Min(minCopStepS, dCopS);
                        Assert.Less(dCopS, 2.2f, $"Police render track distance teleported by {dCopS:F2}m at step {step}.");
                        Assert.Greater(dCopS, 0.05f, $"Police render track distance froze ({dCopS:F3}m) while moving at {copCar.Physics.Speed:F1}m/s at step {step}.");
                        Assert.Less(dCopLat, 1.2f, $"Police render lateral jumped by {dCopLat:F2}m at step {step}.");
                    }

                    prevAiS = currAiS;
                    prevAiLat = currAiLat;
                    prevCopS = currCopS;
                    prevCopLat = currCopLat;
                }

                Assert.Greater(aiCheckedSteps, 200, "AI car should stay above 10 m/s through the city corners.");
                Assert.Greater(copCheckedSteps, 200, "Police car should stay above 10 m/s through the city corners.");
                Assert.Greater(minAiStepS, 0.05f);
                Assert.Greater(minCopStepS, 0.05f);
                Assert.Less(maxAiStepS, 2.2f);
                Assert.Less(maxCopStepS, 2.2f);
            }
            finally
            {
                if (cityDef != null)
                {
                    UnityEngine.Object.DestroyImmediate(cityDef);
                }
            }
        }

        [Test]
        public void PoliceRacerDriver_WhenPinningSlowPlayer_DoesNotTeleportOrFlipFlankSideErratically()
        {
            var trackGo = TrackCleanup(new GameObject("PinStabilityTrack"));
            var playerGo = TrackCleanup(new GameObject("PinStabilityPlayer"));
            var copGo = TrackCleanup(new GameObject("PinStabilityCop"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);
            Vector2 right0 = new Vector2(dir0.y, -dir0.x);
            float heading0 = Mathf.Atan2(dir0.y, dir0.x);

            Car playerCar = playerGo.AddComponent<Car>();
            PlayerDriver playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());
            playerCar.Initialize(playerDriver, wp0 + dir0 * 20f, heading0, track);

            Car copCar = copGo.AddComponent<Car>();
            PoliceRacerDriver copDriver = copGo.AddComponent<PoliceRacerDriver>();
            copDriver.ConfigurePolice(playerCar, "COP-PIN");
            copDriver.ApplyWaveTuning(28f, 0f);
            copCar.Initialize(copDriver, wp0 + dir0 * 17f + right0 * 1.2f, heading0, track);

            // 1. Pin slow player for 3.0s (> stuckTimeout = 2.0s) with low police speed (< 2.5 m/s)
            // Police must NOT teleport away via stuck ResetToTrackPoint.
            const float dt = 0.02f;
            for (int step = 0; step < 150; step++)
            {
                Vector2 pPos = playerCar.Physics.Position;
                playerCar.Physics.SetVelocity(dir0 * 1.5f);
                copCar.Physics.SetVelocity(dir0 * 1.2f);
                Vector2 prevCopPos = copCar.Physics.Position;

                copDriver.DecideInput(copCar, track);
                float jumpDist = Vector2.Distance(prevCopPos, copCar.Physics.Position);
                Assert.Less(jumpDist, 3.0f, $"Police unexpectedly teleported ({jumpDist:F2}m) while pinning slow player at step {step}.");
                Assert.LessOrEqual(Vector2.Distance(pPos, copCar.Physics.Position), 10f);
            }

            // 2. Oscillate police laterally by +/-0.4m across player (within 1.5m flank deadband):
            // locked flank side must stay stable rather than flipping sign every tick.
            int steerSignFlips = 0;
            int prevSign = 0;
            for (int step = 0; step < 30; step++)
            {
                float tinyOffset = (step % 2 == 0) ? 0.4f : -0.4f;
                Vector2 pPos = playerCar.Physics.Position;
                copCar.Physics.SetPosition(pPos - dir0 * 4f + right0 * tinyOffset);
                copCar.Physics.SetVelocity(dir0 * 18f);
                copCar.StepPhysics(dt, track);

                VehicleInput inp = copDriver.DecideInput(copCar, track);
                int sign = Mathf.Abs(inp.steering) > 0.05f ? (inp.steering > 0f ? 1 : -1) : prevSign;
                if (prevSign != 0 && sign != 0 && sign != prevSign)
                {
                    steerSignFlips++;
                }
                if (sign != 0) prevSign = sign;
            }

            Assert.LessOrEqual(steerSignFlips, 2, $"Police steering flipped side {steerSignFlips} times under +/-0.4m lateral jitter.");
        }

        [Test]
        public void WantedPursuit_SpawnsOnlyPoliceAgainstPlayer_AndPoliceKickTargetsOnlyPlayer()
        {
            var host = TrackCleanup(new GameObject("WantedOnlyPoliceHost"));
            var trackGo = TrackCleanup(new GameObject("WantedOnlyPoliceTrack"));
            var playerGo = TrackCleanup(new GameObject("WantedOnlyPolicePlayer"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            var playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());

            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            var upgrades = new CarUpgradeSystem(storage, codec, "memory://wanted_only_police.json", VehicleStats.Default);

            var gm = host.AddComponent<GameManager>();
            var policeCtrl = host.AddComponent<PoliceChaseController>();

            SetPrivateField(gm, "track", track);
            SetPrivateField(gm, "playerCar", playerCar);
            SetPrivateField(gm, "playerDriver", playerDriver);
            SetPrivateField(gm, "policeController", policeCtrl);
            SetPrivateField(gm, "aiOpponentCount", 3);
            gm.ConfigureServices(storage: storage, jsonCodec: codec, upgradeSystem: upgrades);
            InvokePrivateMethod(gm, "SpawnOrSyncOpponents");

            // Classic mode spawns AI rivals alongside player
            Assert.GreaterOrEqual(gm.AllCars.Count, 4);
            bool hasAiInClassic = false;
            for (int i = 0; i < gm.AllCars.Count; i++)
            {
                if (gm.AllCars[i] != playerCar && gm.AllCars[i].Driver is AIRacerDriver)
                {
                    hasAiInClassic = true;
                    TrackCleanup(gm.AllCars[i].gameObject);
                }
            }
            Assert.IsTrue(hasAiInClassic, "Classic mode must include AIRacerDriver rivals.");

            // WantedPursuit disables normal AI racers so only Police pursue the player
            gm.SetGameMode(GameModeType.WantedPursuit);
            gm.StartRace();

            for (int i = 0; i < gm.AllCars.Count; i++)
            {
                Car c = gm.AllCars[i];
                Assert.IsNotInstanceOf<AIRacerDriver>(c.Driver, "WantedPursuit must not include regular AIRacerDriver opponents.");
                if (c != playerCar)
                {
                    Assert.IsInstanceOf<PoliceRacerDriver>(c.Driver);
                }
            }
            Assert.AreEqual(1 + policeCtrl.ActivePoliceUnitCount, gm.AllCars.Count);

            // Police kick targets only Player, never another Police unit
            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);
            Vector2 right0 = new Vector2(dir0.y, -dir0.x);
            float heading0 = Mathf.Atan2(dir0.y, dir0.x);

            var cop2Go = TrackCleanup(new GameObject("ExtraCop"));
            Car cop1 = policeCtrl.ActivePoliceCars[0];
            Car cop2 = cop2Go.AddComponent<Car>();
            cop2.ConfigureIdentity(false, PoliceChaseController.PoliceBikeBlue);
            PoliceRacerDriver cop2Driver = cop2Go.AddComponent<PoliceRacerDriver>();
            cop2Driver.ConfigurePolice(playerCar, "COP-2");
            cop2.Initialize(cop2Driver, wp0 + dir0 * 10f + right0 * 1.4f, heading0, track);
            cop1.Initialize(cop1.Driver, wp0 + dir0 * 10f, heading0, track);
            playerCar.Initialize(playerDriver, wp0 + dir0 * 50f, heading0, track);

            var testCars = new List<Car> { playerCar, cop1, cop2 };
            Assert.IsTrue(cop1.TryStartKick(1, 0.34f, 0.58f));
            for (int step = 0; step < 12; step++)
            {
                cop1.StepPhysics(0.02f, track);
                Car hit = RaceCombatSystem.TryResolveKickHitStatic(cop1, testCars, 2.2f, 2.2f, 8f, out _);
                Assert.IsNull(hit, "Police kick must never hit another Police car.");
            }

            // Switching back to ClassicRace restores AI rivals cleanly
            gm.SetGameMode(GameModeType.ClassicRace);
            bool hasAiBack = false;
            for (int i = 0; i < gm.AllCars.Count; i++)
            {
                if (gm.AllCars[i].Driver is AIRacerDriver) hasAiBack = true;
            }
            Assert.IsTrue(hasAiBack, "Switching back to ClassicRace must restore AI opponents.");
        }

        [Test]
        public void WantedPursuit_PlayerKickedByPoliceThreeTimes_TriggersDefeatAndFiresObserverEvents()
        {
            var host = TrackCleanup(new GameObject("KickDefeatHost"));
            var trackGo = TrackCleanup(new GameObject("KickDefeatTrack"));
            var playerGo = TrackCleanup(new GameObject("KickDefeatPlayer"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            var playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());

            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            var upgrades = new CarUpgradeSystem(storage, codec, "memory://kick_defeat.json", VehicleStats.Default);

            var gm = host.AddComponent<GameManager>();
            var policeCtrl = host.AddComponent<PoliceChaseController>();
            var raceHud = host.AddComponent<RaceHUD>();

            SetPrivateField(gm, "track", track);
            SetPrivateField(gm, "playerCar", playerCar);
            SetPrivateField(gm, "playerDriver", playerDriver);
            SetPrivateField(gm, "policeController", policeCtrl);
            SetPrivateField(gm, "raceHud", raceHud);
            SetPrivateField(gm, "aiOpponentCount", 0);
            gm.ConfigureServices(storage: storage, jsonCodec: codec, upgradeSystem: upgrades);
            InvokePrivateMethod(gm, "SpawnOrSyncOpponents");

            gm.SetGameMode(GameModeType.WantedPursuit);
            raceHud.Bind(gm, playerCar, null, track);
            if (raceHud.HudCanvas != null) TrackCleanup(raceHud.HudCanvas.gameObject);

            gm.StartRace();
            gm.TransitionTo(GameFlowState.Racing);
            var wantedRule = (WantedPursuitModeRule)gm.ActiveModeRule;

            var hitEvents = new List<int>();
            PursuitResult endedResult = default;
            bool endedFired = false;
            wantedRule.PlayerHitByPolice += (hits, max) => hitEvents.Add(hits);
            wantedRule.PursuitEnded += res => { endedResult = res; endedFired = true; };

            wantedRule.RecordPlayerKickedByPolice();
            wantedRule.RecordPlayerKickedByPolice();
            Assert.AreEqual(2, wantedRule.PoliceHitsTaken);
            Assert.IsFalse(wantedRule.IsRaceEnded);

            wantedRule.RecordPlayerKickedByPolice();
            Assert.AreEqual(3, wantedRule.PoliceHitsTaken);
            Assert.IsTrue(wantedRule.IsRaceEnded);
            Assert.IsFalse(wantedRule.IsPlayerVictory);
            Assert.IsTrue(wantedRule.IsPlayerBusted);
            Assert.IsTrue(wantedRule.IsDefeatedByPoliceKicks);
            Assert.IsTrue(endedFired);
            Assert.IsTrue(endedResult.IsDefeatedByKicks);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, hitEvents);

            gm.TransitionTo(GameFlowState.Finished);
            raceHud.RefreshHudImmediate(GameFlowState.Finished);
            Assert.AreEqual("THẤT BẠI! (BỊ ĐÁ 3/3)", raceHud.CurrentResultsTitleText);

            // Verify clean Observer unsubscribe
            const BindingFlags lifecycleFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            typeof(RaceHUD).GetMethod("OnDisable", lifecycleFlags).Invoke(raceHud, null);
            Assert.IsFalse(raceHud.IsSubscribed);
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
