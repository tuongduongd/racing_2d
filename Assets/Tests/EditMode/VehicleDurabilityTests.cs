using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace RacingGame.Tests
{
    public class VehicleDurabilityTests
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
        private string _tempDir;
        private bool _hadSavedMode;
        private int _prevSavedMode;
        private bool _hadSavedMap;
        private string _prevSavedMap;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), $"rr2d_dur_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);

            _hadSavedMode = PlayerPrefs.HasKey(GameManager.SelectedGameModePrefKey);
            _prevSavedMode = PlayerPrefs.GetInt(GameManager.SelectedGameModePrefKey, (int)GameModeType.ClassicRace);
            _hadSavedMap = PlayerPrefs.HasKey(MapManager.SelectedMapPrefKey);
            _prevSavedMap = PlayerPrefs.GetString(MapManager.SelectedMapPrefKey, string.Empty);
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

            if (!string.IsNullOrEmpty(_tempDir) && Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }

            if (_hadSavedMode) PlayerPrefs.SetInt(GameManager.SelectedGameModePrefKey, _prevSavedMode);
            else PlayerPrefs.DeleteKey(GameManager.SelectedGameModePrefKey);

            if (_hadSavedMap) PlayerPrefs.SetString(MapManager.SelectedMapPrefKey, _prevSavedMap);
            else PlayerPrefs.DeleteKey(MapManager.SelectedMapPrefKey);

            PlayerPrefs.Save();
        }

        private T TrackCleanup<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null) _cleanup.Add(obj);
            return obj;
        }

        [Test]
        public void VehicleDurabilityModel_EnforcesInvariantsCriticalThresholdWreckEventsAndLegacyRestore()
        {
            var clampedModel = new VehicleDurabilityModel(5f);
            Assert.AreEqual(VehicleDurabilityModel.MinMaxDurability, clampedModel.Max, 0.001f);
            Assert.AreEqual(clampedModel.Max, clampedModel.Current, 0.001f);

            var model = new VehicleDurabilityModel(100f);
            int changedEvents = 0;
            int wreckedEvents = 0;
            float lastCurrent = -1f;
            float lastMax = -1f;

            model.DurabilityChanged += (cur, max) =>
            {
                changedEvents++;
                lastCurrent = cur;
                lastMax = max;
            };
            model.VehicleWrecked += () => wreckedEvents++;

            // Non-positive or invalid amounts must be ignored
            Assert.IsFalse(model.ApplyDamage(0f));
            Assert.IsFalse(model.ApplyDamage(-15f));
            Assert.IsFalse(model.ApplyDamage(float.NaN));
            Assert.IsFalse(model.Repair(0f));
            Assert.IsFalse(model.Repair(-10f));
            Assert.IsFalse(model.Repair(10f)); // already full
            Assert.AreEqual(0, changedEvents);
            Assert.AreEqual(0, wreckedEvents);

            // Exact 30% boundary: 30/100 is NOT critical (< 0.30); 29.9/100 IS critical
            Assert.IsTrue(model.ApplyDamage(70f));
            Assert.AreEqual(30f, model.Current, 0.001f);
            Assert.AreEqual(0.30f, model.Normalized, 0.0001f);
            Assert.IsFalse(model.IsCritical);
            Assert.IsFalse(model.IsWrecked);
            Assert.AreEqual(1, changedEvents);
            Assert.AreEqual(30f, lastCurrent, 0.001f);
            Assert.AreEqual(100f, lastMax, 0.001f);

            Assert.IsTrue(model.ApplyDamage(0.1f));
            Assert.IsTrue(model.IsCritical);
            Assert.IsFalse(model.IsWrecked);

            // Overkill damage clamps at 0 and fires VehicleWrecked exactly once
            Assert.IsTrue(model.ApplyDamage(999f));
            Assert.AreEqual(0f, model.Current, 0.0001f);
            Assert.AreEqual(0f, model.Normalized, 0.0001f);
            Assert.IsTrue(model.IsWrecked);
            Assert.AreEqual(1, wreckedEvents);

            // Further damage while wrecked is ignored
            Assert.IsFalse(model.ApplyDamage(10f));
            Assert.AreEqual(1, wreckedEvents);

            // Repair clamps at Max; ResetFull restores 100%
            Assert.IsTrue(model.Repair(45f));
            Assert.AreEqual(45f, model.Current, 0.001f);
            Assert.IsFalse(model.IsWrecked);

            model.ResetFull();
            Assert.AreEqual(100f, model.Current, 0.001f);

            // Legacy mid-race save compatibility: currentDurability <= 0 without isWrecked restores Max
            model.RestoreState(0f, 120f, isWreckedFlag: false);
            Assert.AreEqual(120f, model.Max, 0.001f);
            Assert.AreEqual(120f, model.Current, 0.001f);
            Assert.IsFalse(model.IsWrecked);

            model.RestoreState(0f, 120f, isWreckedFlag: true);
            Assert.AreEqual(0f, model.Current, 0.001f);
            Assert.IsTrue(model.IsWrecked);
        }

        [Test]
        public void ChassisDurabilityDecorator_And_ProgressionRuleEngine_ExtendMaxDurabilityViaExistingUpgrades()
        {
            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            var balance = GameBalanceConfig.CreateDefault();
            var engine = new ProgressionRuleEngine(storage, codec, "memory://dur_prog.json", PureVehicleStats.Default, balance);

            Assert.AreEqual(4, Enum.GetValues(typeof(UpgradeType)).Length, "Garage must keep 4 upgrade categories.");
            Assert.AreEqual(100f, engine.ComputeUpgradedStats().maxDurability, 0.001f);

            engine.AddMoney(2000);
            Assert.IsTrue(engine.BuyUpgrade(UpgradeType.WeightReduction));
            Assert.IsTrue(engine.BuyUpgrade(UpgradeType.WeightReduction));

            PureVehicleStats upgraded = engine.ComputeUpgradedStats();
            Assert.AreEqual(PureVehicleStats.Default.mass - 28f, upgraded.mass, 0.001f);
            Assert.AreEqual(130f, upgraded.maxDurability, 0.001f);

            // Direct Decorator chaining check
            IVehicleStatsProvider customChain = new ChassisDurabilityDecorator(
                new BaseVehicleStatsProvider(PureVehicleStats.Default),
                level: 3,
                durabilityPerLevel: 20f);
            Assert.AreEqual(160f, customChain.GetStats().maxDurability, 0.001f);

            StringAssert.Contains("độ bền", engine.GetUpgradeEffectText(UpgradeType.WeightReduction));
        }

        [Test]
        public void ExternalBalanceConfigLoader_LoadsDurabilityConfig_AndSupportsLegacyJsonFallback()
        {
            var loader = new ExternalBalanceConfigLoader();
            GameBalanceConfig liveCfg = loader.LoadStrict(ExternalBalanceConfigLoader.DefaultConfigPath);
            Assert.AreEqual(100f, liveCfg.defaultVehicleStats.maxDurability, 0.001f);
            Assert.AreEqual(15f, liveCfg.chassisDurabilityPerLevel, 0.001f);
            Assert.AreEqual(18f, liveCfg.solidObstacleDamage, 0.001f);
            Assert.AreEqual(12f, liveCfg.kickDamage, 0.001f);
            Assert.AreEqual(20f, liveCfg.policeKickDamage, 0.001f);
            Assert.AreEqual(4f, liveCfg.wallGrazeDamage, 0.001f);

            // Legacy JSON missing all durability keys must load cleanly and sanitize maxDurability -> 100
            string legacyPath = Path.Combine(_tempDir, "legacy_balance.json");
            File.WriteAllText(legacyPath, @"{
                ""defaultVehicleStats"": { ""mass"": 220, ""enginePower"": 4800, ""brakePower"": 7800, ""grip"": 9.2, ""drag"": 0.48, ""rollingResistance"": 0.8, ""maxSpeed"": 48, ""maxReverseSpeed"": 8, ""turnRate"": 2.4 },
                ""maxUpgradeLevel"": 5,
                ""upgradeCostGrowthFactor"": 1.5,
                ""finishPositionPrizes"": [500, 320, 200, 120, 75]
            }");

            GameBalanceConfig legacyCfg = loader.LoadStrict(legacyPath);
            Assert.AreEqual(100f, legacyCfg.defaultVehicleStats.maxDurability, 0.001f);
            Assert.AreEqual(18f, legacyCfg.solidObstacleDamage, 0.001f);

            // Invalid negative damage or sub-minimum maxDurability must throw domain exception
            GameBalanceConfig invalid = GameBalanceConfig.CreateDefault();
            invalid.solidObstacleDamage = -5f;
            Assert.Throws<InvalidTrackConfigurationException>(() => invalid.ValidateOrThrow());

            GameBalanceConfig invalidDur = GameBalanceConfig.CreateDefault();
            invalidDur.defaultVehicleStats.maxDurability = 10f;
            Assert.Throws<InvalidTrackConfigurationException>(() => invalidDur.ValidateOrThrow());
        }

        [Test]
        public void TrackObstacleSystem_SurfaceHazardsDealZeroDurabilityDamage_WhileSolidObstaclesDamageCar()
        {
            var trackGo = TrackCleanup(new GameObject("DurObsTrack"));
            var obsGo = TrackCleanup(new GameObject("DurObsSys"));
            var carGo = TrackCleanup(new GameObject("DurObsCar"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);
            float heading0 = Mathf.Atan2(dir0.y, dir0.x);

            TrackObstacleSystem obsSystem = obsGo.AddComponent<TrackObstacleSystem>();
            obsSystem.EnableObstacles = true;
            obsSystem.ConfigureDamage(18f);

            Car car = carGo.AddComponent<Car>();
            PlayerDriver driver = carGo.AddComponent<PlayerDriver>();
            driver.SetInputProvider(new FakeInputProvider { Current = new VehicleInput(1f, 0f, 0f) });
            car.Initialize(driver, wp0 + dir0 * 30f, heading0, track);
            car.Physics.SetVelocity(dir0 * 30f);
            car.StepPhysics(0.02f, track);

            // 1. Pothole & OilSlick deal 0 durability damage (TC-111 semantics preserved)
            obsSystem.AddManualObstacle(ObstacleKind.Pothole, car.TrackDistance + 0.2f, car.LateralOffset, 2.2f);
            obsSystem.StepObstacles(track, new[] { car }, 0.02f);
            Assert.AreEqual(100f, car.CurrentDurability, 0.001f, "Pothole must deal 0 durability damage.");

            obsSystem.AddManualObstacle(ObstacleKind.OilSlick, car.TrackDistance + 0.2f, car.LateralOffset, 2.2f);
            obsSystem.StepObstacles(track, new[] { car }, 0.02f);
            Assert.AreEqual(100f, car.CurrentDurability, 0.001f, "OilSlick must deal 0 durability damage.");

            // 2. Solid RoadBarrier deals 18 damage
            obsSystem.AddManualObstacle(ObstacleKind.RoadBarrier, car.TrackDistance + 0.2f, car.LateralOffset, 2.2f);
            obsSystem.StepObstacles(track, new[] { car }, 0.02f);
            Assert.AreEqual(82f, car.CurrentDurability, 0.001f, "RoadBarrier must reduce durability by 18.");

            // 3. Disabling durability damage suppresses impact damage cleanly
            car.DurabilityDamageEnabled = false;
            for (int step = 0; step < 35; step++)
            {
                obsSystem.StepObstacles(track, new[] { car }, 0.02f);
            }
            obsSystem.AddManualObstacle(ObstacleKind.ParkedBus, car.TrackDistance + 0.2f, car.LateralOffset, 2.5f);
            obsSystem.StepObstacles(track, new[] { car }, 0.02f);
            Assert.AreEqual(82f, car.CurrentDurability, 0.001f);
        }

        [Test]
        public void RaceCombatSystem_KickDamagesTarget_AndThreePoliceKicksPreserveWantedKickDefeatRule()
        {
            var trackGo = TrackCleanup(new GameObject("KickDurTrack"));
            var attackerGo = TrackCleanup(new GameObject("KickDurAttacker"));
            var targetGo = TrackCleanup(new GameObject("KickDurTarget"));
            var copGo = TrackCleanup(new GameObject("KickDurCop"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Vector2 wp0 = track.GetWaypoint(0);
            Vector2 dir0 = track.GetTrackDirection(0);
            Vector2 right0 = new Vector2(dir0.y, -dir0.x);
            float heading0 = Mathf.Atan2(dir0.y, dir0.x);

            Car attacker = attackerGo.AddComponent<Car>();
            PlayerDriver playerDriver = attackerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());
            attacker.Initialize(playerDriver, wp0, heading0, track);

            Car target = targetGo.AddComponent<Car>();
            AIRacerDriver aiDriver = targetGo.AddComponent<AIRacerDriver>();
            target.Initialize(aiDriver, wp0 + right0 * 1.4f, heading0, track);

            Car cop = copGo.AddComponent<Car>();
            PoliceRacerDriver copDriver = copGo.AddComponent<PoliceRacerDriver>();
            copDriver.ConfigurePolice(attacker, "COP-DUR");
            cop.Initialize(copDriver, wp0 + right0 * 1.3f, heading0, track);

            var combat = new RaceCombatSystem();
            combat.ConfigureKickDamage(kickDamage: 12f, policeKickDamage: 20f);
            var cars = new List<Car> { attacker, target };

            Assert.IsTrue(attacker.TryStartKick(1, 0.34f, 0.58f));
            Car hit = null;
            for (int step = 0; step < 12; step++)
            {
                attacker.StepPhysics(0.02f, track);
                hit = combat.TryResolveKickHit(attacker, cars, 3.5f, 3.6f, 12f, out _);
                if (hit != null) break;
            }

            Assert.AreSame(target, hit);
            Assert.AreEqual(88f, target.CurrentDurability, 0.001f);

            // Police kick deals 20f -> after 3 police kicks player still has 40f > 0 durability
            var policeVsPlayer = new List<Car> { attacker, cop };
            for (int k = 0; k < 3; k++)
            {
                cop.Initialize(copDriver, attacker.Physics.Position + right0 * 1.3f, heading0, track);
                Assert.IsTrue(cop.TryStartKick(-1, 0.34f, 0.58f));
                Car hitPlayer = null;
                for (int step = 0; step < 12; step++)
                {
                    cop.StepPhysics(0.02f, track);
                    hitPlayer = combat.TryResolveKickHit(cop, policeVsPlayer, 3.5f, 3.6f, 12f, out _);
                    if (hitPlayer != null) break;
                }
                Assert.AreSame(attacker, hitPlayer);
            }

            Assert.AreEqual(40f, attacker.CurrentDurability, 0.001f);
            Assert.IsFalse(attacker.IsWrecked);
        }

        [Test]
        public void WreckingPlayerCar_EndsClassicAndWantedRacesViaTransitionRules_AndReplayResetsDurability()
        {
            var host = TrackCleanup(new GameObject("WreckModeHost"));
            var trackGo = TrackCleanup(new GameObject("WreckModeTrack"));
            var playerGo = TrackCleanup(new GameObject("WreckModePlayer"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            PlayerDriver playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());

            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            var upgrades = new CarUpgradeSystem(storage, codec, "memory://wreck_mode.json", VehicleStats.Default);

            GameManager gm = host.AddComponent<GameManager>();
            LapCheckpointManager lapMgr = host.AddComponent<LapCheckpointManager>();
            PoliceChaseController policeCtrl = host.AddComponent<PoliceChaseController>();
            RaceHUD raceHud = host.AddComponent<RaceHUD>();

            SetPrivateField(gm, "track", track);
            SetPrivateField(gm, "playerCar", playerCar);
            SetPrivateField(gm, "playerDriver", playerDriver);
            SetPrivateField(gm, "lapManager", lapMgr);
            SetPrivateField(gm, "policeController", policeCtrl);
            SetPrivateField(gm, "raceHud", raceHud);
            SetPrivateField(gm, "aiOpponentCount", 0);
            gm.ConfigureServices(storage: storage, jsonCodec: codec, upgradeSystem: upgrades);
            InvokePrivateMethod(gm, "SpawnOrSyncOpponents");
            lapMgr.Initialize(track, new List<Car>(gm.AllCars), 3);
            raceHud.Bind(gm, playerCar, lapMgr, track);
            if (raceHud.HudCanvas != null) TrackCleanup(raceHud.HudCanvas.gameObject);

            // 1. ClassicRace wreck flow
            gm.SetGameMode(GameModeType.ClassicRace);
            gm.StartRace();
            gm.TransitionTo(GameFlowState.Racing);
            Assert.AreEqual(100f, playerCar.CurrentDurability, 0.001f);

            playerCar.ApplyDurabilityDamage(100f);
            Assert.IsTrue(playerCar.IsWrecked);
            Assert.IsTrue(gm.IsPlayerWrecked);
            Assert.IsTrue(gm.IsPlayerFinished());

            var racingState = new RacingState();
            racingState.FixedUpdate(gm, 0.02f);
            Assert.AreEqual(GameFlowState.Finished, gm.CurrentFlowState);
            Assert.AreEqual(0, gm.LastPrizeEarned);
            Assert.AreEqual(0, upgrades.RacesWon);

            raceHud.RefreshHudImmediate(GameFlowState.Finished);
            Assert.IsTrue(raceHud.IsResultsVisible);
            Assert.AreEqual("XE HỎNG HOÀN TOÀN", raceHud.CurrentResultsTitleText);

            // Replay cleanly resets durability and wrecked flag
            gm.StartRace();
            Assert.AreEqual(100f, playerCar.CurrentDurability, 0.001f);
            Assert.IsFalse(playerCar.IsWrecked);
            Assert.IsFalse(gm.IsPlayerWrecked);
            Assert.IsFalse(gm.IsPlayerFinished());

            // 2. WantedPursuit wreck flow
            gm.SetGameMode(GameModeType.WantedPursuit);
            gm.StartRace();
            gm.TransitionTo(GameFlowState.Racing);

            var wantedRule = (WantedPursuitModeRule)gm.ActiveModeRule;
            PursuitResult captured = default;
            bool ended = false;
            wantedRule.PursuitEnded += r => { captured = r; ended = true; };

            playerCar.ApplyDurabilityDamage(100f);
            Assert.IsTrue(ended);
            Assert.IsTrue(captured.IsWrecked);
            Assert.IsFalse(captured.IsBusted);
            Assert.IsTrue(wantedRule.IsPlayerWrecked);
            Assert.IsTrue(wantedRule.IsRaceEnded);

            gm.TransitionToStrict(GameFlowState.Finished);
            raceHud.RefreshHudImmediate(GameFlowState.Finished);
            Assert.AreEqual("XE HỎNG HOÀN TOÀN", raceHud.CurrentResultsTitleText);
        }

        [Test]
        public void MidRaceSaveAndLoad_PreservesDurability_AndLegacySnapshotRestoresFullDurability()
        {
            var sysGo = TrackCleanup(new GameObject("MidDurGMHost"));
            var trackGo = TrackCleanup(new GameObject("MidDurTrack"));
            var playerGo = TrackCleanup(new GameObject("MidDurPlayer"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            PlayerDriver playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetDriverName("Player");
            playerDriver.SetInputProvider(new FakeInputProvider());

            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            var upg = new CarUpgradeSystem(storage, codec, "memory://mid_dur_save.json", VehicleStats.Default);
            var midService = new MidRaceSaveService(storage, codec, "memory://mid_dur_race.json");

            GameManager gm = sysGo.AddComponent<GameManager>();
            LapCheckpointManager lapMgr = sysGo.AddComponent<LapCheckpointManager>();
            RaceHUD raceHud = sysGo.AddComponent<RaceHUD>();

            SetPrivateField(gm, "track", track);
            SetPrivateField(gm, "playerCar", playerCar);
            SetPrivateField(gm, "playerDriver", playerDriver);
            SetPrivateField(gm, "lapManager", lapMgr);
            SetPrivateField(gm, "raceHud", raceHud);
            SetPrivateField(gm, "aiOpponentCount", 0);
            gm.ConfigureServices(storage: storage, jsonCodec: codec, upgradeSystem: upg, midRaceSaveService: midService);
            InvokePrivateMethod(gm, "SpawnOrSyncOpponents");
            lapMgr.Initialize(track, new List<Car>(gm.AllCars), 3);
            raceHud.Bind(gm, playerCar, lapMgr, track);
            if (raceHud.HudCanvas != null) TrackCleanup(raceHud.HudCanvas.gameObject);

            gm.StartRace();
            gm.TransitionTo(GameFlowState.Racing);
            playerCar.ApplyDurabilityDamage(42.5f); // 57.5 remaining
            Assert.AreEqual(57.5f, playerCar.CurrentDurability, 0.001f);

            Assert.IsTrue(gm.SaveMidRaceState());

            // Simulate app restart with full durability before load
            playerCar.ResetDurabilityFull();
            Assert.AreEqual(100f, playerCar.CurrentDurability, 0.001f);

            Assert.IsTrue(gm.LoadMidRaceState());
            Assert.AreEqual(57.5f, playerCar.CurrentDurability, 0.01f);
            Assert.AreEqual(0.575f, raceHud.DisplayedDurabilityFill, 0.01f);
            Assert.AreEqual("58%", raceHud.CurrentDurabilityText);

            // Legacy snapshot without durability fields (currentDurability = 0, isWrecked = false) must restore full
            var legacySnap = new MidRaceSaveData
            {
                mapId = "city_morning",
                totalLaps = 3,
                difficulty = (int)DifficultyLevel.Normal,
                raceTime = 12f,
                racers = new List<RacerMidRaceSnapshot>
                {
                    new RacerMidRaceSnapshot
                    {
                        racerName = "Player",
                        isPlayer = true,
                        posX = track.GetWaypoint(0).x,
                        posY = track.GetWaypoint(0).y,
                        currentDurability = 0f,
                        isWrecked = false
                    }
                }
            };
            midService.SaveSnapshot(legacySnap);
            playerCar.ApplyDurabilityDamage(75f);
            Assert.IsTrue(gm.LoadMidRaceState());
            Assert.AreEqual(100f, playerCar.CurrentDurability, 0.001f);
        }

        [Test]
        public void RaceHUD_And_Vfx_ReactToDurabilityObserver_AndUnsubscribeWithoutNullRef()
        {
            var trackGo = TrackCleanup(new GameObject("HudDurTrack"));
            var playerGo = TrackCleanup(new GameObject("HudDurPlayer"));
            var sysGo = TrackCleanup(new GameObject("HudDurSys"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            PlayerDriver playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());
            playerCar.Initialize(playerDriver, track.GetWaypoint(0), 0f, track);

            GameManager gm = sysGo.AddComponent<GameManager>();
            LapCheckpointManager lapMgr = sysGo.AddComponent<LapCheckpointManager>();
            RaceHUD raceHud = sysGo.AddComponent<RaceHUD>();
            RaceVfxController vfx = sysGo.AddComponent<RaceVfxController>();
            vfx.Initialize(null);

            SetPrivateField(gm, "track", track);
            SetPrivateField(gm, "playerCar", playerCar);
            SetPrivateField(gm, "playerDriver", playerDriver);
            SetPrivateField(gm, "lapManager", lapMgr);
            SetPrivateField(gm, "raceHud", raceHud);
            SetPrivateField(gm, "aiOpponentCount", 0);
            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            gm.ConfigureServices(storage: storage, jsonCodec: codec, upgradeSystem: new CarUpgradeSystem(storage, codec, "memory://hud_dur.json", VehicleStats.Default));

            lapMgr.Initialize(track, new List<Car> { playerCar }, 3);
            raceHud.Bind(gm, playerCar, lapMgr, track);
            if (raceHud.HudCanvas != null) TrackCleanup(raceHud.HudCanvas.gameObject);

            gm.TransitionTo(GameFlowState.Racing);
            raceHud.RefreshHudImmediate(GameFlowState.Racing);

            Assert.IsTrue(raceHud.IsDurabilityBarVisible);
            Assert.AreEqual(1f, raceHud.DisplayedDurabilityFill, 0.001f);
            Assert.AreEqual("100%", raceHud.CurrentDurabilityText);

            // Damage to 25% -> critical state activates smoke VFX + HUD update
            playerCar.ApplyDurabilityDamage(75f);
            Assert.IsTrue(playerCar.IsDurabilityCritical);
            Assert.AreEqual(0.25f, raceHud.DisplayedDurabilityFill, 0.01f);
            Assert.AreEqual("25%", raceHud.CurrentDurabilityText);

            vfx.SetDamageCriticalActive(playerCar.IsDurabilityCritical);
            vfx.UpdateFrameEffects(0.02f, 0.7f, false, true, Vector3.zero);
            Assert.IsTrue(vfx.IsDamageCriticalActive);
            Assert.IsNotNull(vfx.DamageSmokeParticleSystem);
            Assert.Greater(vfx.DamageSmokeParticleSystem.emission.rateOverTime.constant, 0f);

            // Wreck fires flash banner on RaceHUD
            playerCar.ApplyDurabilityDamage(25f);
            Assert.AreEqual(0f, raceHud.DisplayedDurabilityFill, 0.001f);
            Assert.AreEqual("0%", raceHud.CurrentDurabilityText);
            Assert.IsTrue(raceHud.IsFlashVisible);
            StringAssert.Contains("XE HỎNG", raceHud.CurrentFlashText);

            // Unsubscribe symmetry check
            const BindingFlags lifecycleFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            typeof(RaceHUD).GetMethod("OnDisable", lifecycleFlags).Invoke(raceHud, null);
            Assert.IsFalse(raceHud.IsSubscribed);
            typeof(RaceHUD).GetMethod("OnDestroy", lifecycleFlags).Invoke(raceHud, null);
            UnityEngine.Object.DestroyImmediate(raceHud);

            Assert.DoesNotThrow(() =>
            {
                playerCar.ResetDurabilityFull();
                playerCar.ApplyDurabilityDamage(50f);
                playerCar.ApplyDurabilityDamage(50f);
            });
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
