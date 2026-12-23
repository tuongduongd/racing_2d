using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace RacingGame.Tests
{
    public class LeaderboardServiceTests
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

        [SetUp]
        public void SetUp()
        {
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
        public void LeaderboardService_ClassicMode_SortsAscendingWithBestLapTieBreak_CapsTop10AndTracksRecords()
        {
            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            var lb = new LeaderboardService(storage, codec, "memory://lb_classic.json");

            // Insert 11 runs on city_morning -> capped to Top 10
            for (int i = 0; i < 11; i++)
            {
                float time = 130f + i * 2f;
                lb.RecordClassicResult("city_morning", $"Racer_{i}", time, 42f + i * 0.5f, 1, 3, DifficultyLevel.Normal);
            }

            IReadOnlyList<HighScoreEntry> cityTop = lb.GetTopEntries(LeaderboardMode.ClassicRace, "city_morning");
            Assert.AreEqual(10, cityTop.Count, "Classic leaderboard must cap at Top 10 per map.");
            Assert.AreEqual(130f, cityTop[0].finishTime, 0.001f);
            Assert.AreEqual(148f, cityTop[9].finishTime, 0.001f);

            // Tie-break by bestLapTime when totalTime is identical (130f)
            LeaderboardRecordResult tieFaster = lb.RecordClassicResult(
                "city_morning", "FastLap", 130f, 38.5f, 1, 3, DifficultyLevel.Normal);
            Assert.IsTrue(tieFaster.Recorded);
            Assert.IsTrue(tieFaster.IsNewRecord);
            Assert.AreEqual(1, tieFaster.Rank);
            Assert.AreEqual("A", tieFaster.Grade); // avgLap 43.33s > 42s on Normal -> A

            // New fastest overall on Hard -> S grade and New Record
            LeaderboardRecordResult newRecord = lb.RecordClassicResult(
                "city_morning", "Champion", 118f, 37.2f, 1, 3, DifficultyLevel.Hard);
            Assert.IsTrue(newRecord.IsNewRecord);
            Assert.AreEqual(1, newRecord.Rank);
            Assert.AreEqual("S", newRecord.Grade);
            Assert.AreEqual(newRecord.EntryId, lb.LatestEntryId);

            // Too slow to enter Top 10 -> Rank == 0 and IsNewRecord == false
            LeaderboardRecordResult outsideTop10 = lb.RecordClassicResult(
                "city_morning", "SlowPoke", 250f, 80f, 4, 3, DifficultyLevel.Easy);
            Assert.IsTrue(outsideTop10.Recorded);
            Assert.AreEqual(0, outsideTop10.Rank);
            Assert.IsFalse(outsideTop10.IsNewRecord);
            Assert.AreEqual("C", outsideTop10.Grade);

            // Separate map keeps independent Top 10
            lb.RecordClassicResult("coastal_highway", "CoastalAce", 145f, 46f, 2, 3, DifficultyLevel.Normal);
            Assert.AreEqual(10, lb.GetTopEntries(LeaderboardMode.ClassicRace, "city_morning").Count);
            Assert.AreEqual(1, lb.GetTopEntries(LeaderboardMode.ClassicRace, "coastal_highway").Count);
        }

        [Test]
        public void LeaderboardService_WantedPursuit_SortsDescendingByDistanceStarsKicks_AndCapsTop10()
        {
            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            var lb = new LeaderboardService(storage, codec, "memory://lb_pursuit.json");

            for (int i = 0; i < 12; i++)
            {
                lb.RecordPursuitResult(
                    "neon_night",
                    $"Runner_{i}",
                    500f + i * 100f,
                    30f + i * 4f,
                    maxWantedStars: 2,
                    policeKicksCount: i % 3,
                    DifficultyLevel.Normal);
            }

            IReadOnlyList<HighScoreEntry> top = lb.GetTopEntries(LeaderboardMode.WantedPursuit, "neon_night");
            Assert.AreEqual(10, top.Count, "Wanted Pursuit leaderboard must cap at Top 10 per map.");
            Assert.AreEqual(1600f, top[0].distanceSurvivedMeters, 0.01f);
            Assert.AreEqual(700f, top[9].distanceSurvivedMeters, 0.01f);

            // Same distance (1600m) but higher stars & kicks breaks tie to rank #1
            LeaderboardRecordResult recordTie = lb.RecordPursuitResult(
                "neon_night", "NightLegend", 1600f, 95f, maxWantedStars: 3, policeKicksCount: 5, DifficultyLevel.Hard);
            Assert.IsTrue(recordTie.IsNewRecord);
            Assert.AreEqual(1, recordTie.Rank);
            Assert.AreEqual("S", recordTie.Grade);

            // Classic entries must remain completely isolated from Pursuit entries
            Assert.AreEqual(0, lb.GetTopEntries(LeaderboardMode.ClassicRace, "neon_night").Count);
        }

        [Test]
        public void ShipperRankCalculator_EvaluatesAllFourCareerTiersAndRaceGrades()
        {
            Assert.AreEqual("S", ShipperRankCalculator.CalculateClassicGrade(1, 120f, 3, DifficultyLevel.Normal));
            Assert.AreEqual("A", ShipperRankCalculator.CalculateClassicGrade(1, 140f, 3, DifficultyLevel.Normal));
            Assert.AreEqual("S", ShipperRankCalculator.CalculateClassicGrade(1, 145f, 3, DifficultyLevel.Hard));
            Assert.AreEqual("A", ShipperRankCalculator.CalculateClassicGrade(2, 130f, 3, DifficultyLevel.Normal));
            Assert.AreEqual("B", ShipperRankCalculator.CalculateClassicGrade(3, 150f, 3, DifficultyLevel.Normal));
            Assert.AreEqual("C", ShipperRankCalculator.CalculateClassicGrade(5, 190f, 3, DifficultyLevel.Normal));

            Assert.AreEqual("S", ShipperRankCalculator.CalculatePursuitGrade(1550f, 3, 2));
            Assert.AreEqual("S", ShipperRankCalculator.CalculatePursuitGrade(900f, 3, 3));
            Assert.AreEqual("A", ShipperRankCalculator.CalculatePursuitGrade(850f, 2, 0));
            Assert.AreEqual("B", ShipperRankCalculator.CalculatePursuitGrade(350f, 1, 0));
            Assert.AreEqual("C", ShipperRankCalculator.CalculatePursuitGrade(120f, 1, 0));

            ShipperRankInfo t0 = ShipperRankCalculator.CalculateCareerRank(0, 1, 1, 0, 100f); // 20 + 40 + 10 = 70
            Assert.AreEqual(0, t0.TierIndex);
            Assert.AreEqual("Tân Binh", t0.Title);

            ShipperRankInfo t1 = ShipperRankCalculator.CalculateCareerRank(2, 3, 3, 0, 200f); // 240 + 60 + 120 + 20 = 440
            Assert.AreEqual(1, t1.TierIndex);
            Assert.AreEqual("Giao Nhanh", t1.Title);

            ShipperRankInfo t2 = ShipperRankCalculator.CalculateCareerRank(5, 7, 6, 2, 500f); // 600 + 140 + 240 + 200 + 50 = 1230
            Assert.AreEqual(2, t2.TierIndex);
            Assert.AreEqual("Chiến Thần Phố Đêm", t2.Title);

            ShipperRankInfo t3 = ShipperRankCalculator.CalculateCareerRank(10, 14, 12, 4, 1500f); // > 2000
            Assert.AreEqual(3, t3.TierIndex);
            Assert.AreEqual("Huyền Thoại Shipper", t3.Title);
            Assert.AreEqual(1f, t3.ProgressToNextTier, 0.001f);
        }

        [Test]
        public void LeaderboardService_RoundTripAndCorruptJson_ThrowsStrictAndRecoversSafely()
        {
            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            const string path = "memory://lb_roundtrip.json";

            var writer = new LeaderboardService(storage, codec, path);
            LeaderboardRecordResult cRes = writer.RecordClassicResult("city_morning", "Bạn", 112.4f, 36.2f, 1, 3, DifficultyLevel.Normal);
            LeaderboardRecordResult pRes = writer.RecordPursuitResult("neon_night", "Bạn", 1620f, 75f, 3, 4, DifficultyLevel.Hard);

            var reader = new LeaderboardService(storage, codec, path);
            Assert.IsTrue(reader.LoadStrict());
            Assert.AreEqual(2, reader.TotalRecordedRaces);
            Assert.AreEqual(2, reader.TotalSGradeCount);
            Assert.AreEqual(1620f, reader.BestPursuitDistanceMeters, 0.01f);
            Assert.AreEqual(pRes.EntryId, reader.LatestEntryId);

            IReadOnlyList<HighScoreEntry> classic = reader.GetTopEntries(LeaderboardMode.ClassicRace, "city_morning");
            Assert.AreEqual(1, classic.Count);
            Assert.AreEqual(cRes.EntryId, classic[0].entryId);
            Assert.AreEqual(36.2f, classic[0].bestLapTime, 0.001f);

            // Corrupt JSON must throw SaveDataCorruptedException in LoadStrict() and recover cleanly in Load()
            storage.WriteAllText(path, "{{CORRUPT_LEADERBOARD_JSON!!!");
            SaveDataCorruptedException ex = Assert.Throws<SaveDataCorruptedException>(() => reader.LoadStrict());
            Assert.AreEqual("SAVE_CORRUPTED", ex.ErrorCode);

            Assert.IsFalse(reader.Load());
            Assert.AreEqual(0, reader.TotalRecordedRaces);
        }

        [Test]
        public void GameManager_DI_RecordsBothModesToLeaderboardService_AndUpdatesRaceHudBadge()
        {
            var host = TrackCleanup(new GameObject("LbGMHost"));
            var trackGo = TrackCleanup(new GameObject("LbTrack"));
            var playerGo = TrackCleanup(new GameObject("LbPlayer"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            PlayerDriver playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetDriverName("Bạn");
            playerDriver.SetInputProvider(new FakeInputProvider());

            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            var upgrades = new CarUpgradeSystem(storage, codec, "memory://lb_gm_save.json", VehicleStats.Default);
            var lbService = new LeaderboardService(storage, codec, "memory://lb_gm_board.json");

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
            SetPrivateField(gm, "totalLaps", 1);
            gm.ConfigureServices(storage: storage, jsonCodec: codec, upgradeSystem: upgrades, leaderboardService: lbService);
            InvokePrivateMethod(gm, "SpawnOrSyncOpponents");

            lapMgr.Initialize(track, new List<Car>(gm.AllCars), 1);
            raceHud.Bind(gm, playerCar, lapMgr, track);
            if (raceHud.HudCanvas != null) TrackCleanup(raceHud.HudCanvas.gameObject);

            // 1. Classic Race finish -> S grade + KỶ LỤC MỚI!
            gm.SetGameMode(GameModeType.ClassicRace);
            gm.StartRace();
            gm.TransitionTo(GameFlowState.Racing);

            RacerProgress prog = lapMgr.GetProgress(playerCar);
            Assert.IsNotNull(prog);
            MethodInfo completeLap = typeof(RacerProgress).GetMethod("CompleteLap", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo markFinished = typeof(RacerProgress).GetMethod("MarkFinished", BindingFlags.Instance | BindingFlags.NonPublic);
            completeLap.Invoke(prog, new object[] { 34.5f });
            markFinished.Invoke(prog, new object[] { 1, 34.5f });

            gm.TransitionToStrict(GameFlowState.Finished);
            raceHud.RefreshHudImmediate(GameFlowState.Finished);

            Assert.IsTrue(gm.LastRaceIsNewRecord);
            Assert.AreEqual("S", gm.LastRaceGrade);
            Assert.AreEqual(1, gm.LastLeaderboardRank);
            Assert.IsTrue(raceHud.IsResultsBadgeVisible);
            StringAssert.Contains("Hạng S", raceHud.CurrentResultsBadgeText);
            StringAssert.Contains("KỶ LỤC MỚI!", raceHud.CurrentResultsBadgeText);

            // 2. Wanted Pursuit finish -> recorded into Pursuit leaderboard
            gm.SetGameMode(GameModeType.WantedPursuit);
            gm.StartRace();
            gm.TransitionTo(GameFlowState.Racing);
            var wantedRule = (WantedPursuitModeRule)gm.ActiveModeRule;
            wantedRule.AddSurvivedDistance(1550f);
            wantedRule.RecordPoliceKick();
            wantedRule.RecordPoliceKick();
            wantedRule.RecordPoliceKick();
            playerCar.ApplyDurabilityDamage(100f); // wreck ends run cleanly

            gm.TransitionToStrict(GameFlowState.Finished);
            raceHud.RefreshHudImmediate(GameFlowState.Finished);

            Assert.IsTrue(gm.LastRaceIsNewRecord);
            Assert.AreEqual("S", gm.LastRaceGrade);
            Assert.AreEqual(1, lbService.GetTopEntries(LeaderboardMode.WantedPursuit).Count);
            Assert.IsTrue(raceHud.IsResultsBadgeVisible);
            StringAssert.Contains("KỶ LỤC MỚI!", raceHud.CurrentResultsBadgeText);
        }

        [Test]
        public void GameMenuUI_LeaderboardModal_FiltersModesAndMapsHighlightsLatestAndManagesQuitButton()
        {
            var host = TrackCleanup(new GameObject("LbMenuHost"));
            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            var upg = new CarUpgradeSystem(storage, codec, "memory://lb_menu_save.json", VehicleStats.Default);
            upg.AwardRaceResult(1, 40f); // 1 win + 1 played + 3 records + 2 S + 1620m = 622 pts -> Giao Nhanh

            var lb = new LeaderboardService(storage, codec, "memory://lb_menu_board.json");
            lb.RecordClassicResult("city_morning", "Đối thủ 1", 128.5f, 41.2f, 2, 3, DifficultyLevel.Normal);
            lb.RecordClassicResult("city_morning", "Bạn", 115.0f, 37.5f, 1, 3, DifficultyLevel.Hard);
            lb.RecordPursuitResult("neon_night", "Bạn", 1620f, 82f, 3, 4, DifficultyLevel.Hard);

            GameMenuUI menuUi = host.AddComponent<GameMenuUI>();
            menuUi.BindStandaloneSaveSystem(upg);
            menuUi.BindStandaloneLeaderboardService(lb);
            menuUi.InitializeStandaloneLobby();
            if (menuUi.MenuCanvas != null) TrackCleanup(menuUi.MenuCanvas.gameObject);

            Assert.IsNotNull(menuUi.LeaderboardButton);
            Assert.IsTrue(menuUi.OuterQuitButton.gameObject.activeSelf);
            Assert.IsFalse(menuUi.IsLeaderboardOpen);

            menuUi.OpenLeaderboardModal();
            Assert.IsTrue(menuUi.IsLeaderboardOpen);
            Assert.IsFalse(menuUi.OuterQuitButton.gameObject.activeSelf, "OuterQuitButton must hide when Leaderboard modal is open.");
            Assert.AreEqual("Giao Nhanh", menuUi.CurrentLeaderboardRankTitle);

            menuUi.SelectLeaderboardMode(LeaderboardMode.ClassicRace);
            menuUi.SelectLeaderboardMap("city_morning");
            Assert.AreEqual(2, menuUi.LeaderboardRowCount);
            StringAssert.Contains("Bạn", menuUi.GetLeaderboardRowText(0));
            StringAssert.Contains("Hạng S", menuUi.GetLeaderboardRowText(0));

            menuUi.SelectLeaderboardMode(LeaderboardMode.WantedPursuit);
            menuUi.SelectLeaderboardMap("neon_night");
            Assert.AreEqual(1, menuUi.LeaderboardRowCount);
            Assert.IsTrue(menuUi.IsLeaderboardRowHighlighted(0), "Latest record row must be highlighted.");
            string pursuitRowClean = menuUi.GetLeaderboardRowText(0).Replace(",", string.Empty).Replace(".", string.Empty);
            StringAssert.Contains("1620 m", pursuitRowClean);

            menuUi.CloseLeaderboardModal();
            Assert.IsFalse(menuUi.IsLeaderboardOpen);
            Assert.IsTrue(menuUi.OuterQuitButton.gameObject.activeSelf);
        }

        [Test]
        public void ProgressionRuleEngine_SanitizesAndPersistsPlayerName_WithLegacyJsonBackwardsCompatibility()
        {
            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            const string path = "memory://player_name_save.json";

            var engine = new ProgressionRuleEngine(storage, codec, path, PureVehicleStats.Default);
            Assert.AreEqual(ProgressionRuleEngine.DefaultPlayerName, engine.PlayerName);

            // Sanitizes whitespace, rich-text angle brackets, and max length
            Assert.AreEqual("Bạn", ProgressionRuleEngine.SanitizePlayerName("   \t\n  "));
            Assert.AreEqual("Minh bShipper/b", ProgressionRuleEngine.SanitizePlayerName("  Minh   <b>Shipper</b>  "));
            Assert.AreEqual(
                ProgressionRuleEngine.MaxPlayerNameLength,
                ProgressionRuleEngine.SanitizePlayerName("TayĐuaSiêuHạngĐườngPhốĐêm").Length);

            Assert.IsTrue(engine.SetPlayerName("  Hải Đăng  "));
            Assert.AreEqual("Hải Đăng", engine.PlayerName);

            var reloaded = new ProgressionRuleEngine(storage, codec, path, PureVehicleStats.Default);
            Assert.IsTrue(reloaded.LoadStrict());
            Assert.AreEqual("Hải Đăng", reloaded.PlayerName);

            // Legacy JSON without playerName field must load cleanly with default "Bạn"
            storage.WriteAllText(path, "{\"money\":350,\"engineLevel\":1}");
            Assert.IsTrue(reloaded.LoadStrict());
            Assert.AreEqual(350, reloaded.Money);
            Assert.AreEqual(ProgressionRuleEngine.DefaultPlayerName, reloaded.PlayerName);

            // ResetProgress restores default name
            reloaded.SetPlayerName("Shipper Pro");
            reloaded.ResetProgress();
            Assert.AreEqual(ProgressionRuleEngine.DefaultPlayerName, reloaded.PlayerName);
        }

        [Test]
        public void GameMenuUI_And_GameManager_CustomPlayerName_PersistsAndDisplaysOnLeaderboard()
        {
            var host = TrackCleanup(new GameObject("PlayerNameHost"));
            var trackGo = TrackCleanup(new GameObject("PlayerNameTrack"));
            var playerGo = TrackCleanup(new GameObject("PlayerNamePlayer"));

            WaypointTrack track = trackGo.AddComponent<WaypointTrack>();
            track.BuildDefaultCircuit();
            Car playerCar = playerGo.AddComponent<Car>();
            PlayerDriver playerDriver = playerGo.AddComponent<PlayerDriver>();
            playerDriver.SetInputProvider(new FakeInputProvider());

            var storage = new InMemorySaveStorage();
            var codec = new UnityJsonCodec();
            const string savePath = "memory://custom_name_save.json";
            var upg = new CarUpgradeSystem(storage, codec, savePath, VehicleStats.Default);
            var lb = new LeaderboardService(storage, codec, "memory://custom_name_board.json");

            GameManager gm = host.AddComponent<GameManager>();
            LapCheckpointManager lapMgr = host.AddComponent<LapCheckpointManager>();
            PoliceChaseController policeCtrl = host.AddComponent<PoliceChaseController>();
            GameMenuUI menuUi = host.AddComponent<GameMenuUI>();

            SetPrivateField(gm, "track", track);
            SetPrivateField(gm, "playerCar", playerCar);
            SetPrivateField(gm, "playerDriver", playerDriver);
            SetPrivateField(gm, "lapManager", lapMgr);
            SetPrivateField(gm, "policeController", policeCtrl);
            SetPrivateField(gm, "menuUi", menuUi);
            SetPrivateField(gm, "aiOpponentCount", 0);
            SetPrivateField(gm, "totalLaps", 1);
            gm.ConfigureServices(storage: storage, jsonCodec: codec, upgradeSystem: upg, leaderboardService: lb);
            InvokePrivateMethod(gm, "SetupReferences");
            InvokePrivateMethod(gm, "SpawnOrSyncOpponents");
            lapMgr.Initialize(track, new List<Car>(gm.AllCars), 1);
            menuUi.Bind(gm);
            if (menuUi.MenuCanvas != null) TrackCleanup(menuUi.MenuCanvas.gameObject);

            Assert.IsNotNull(menuUi.PlayerNameInputField);
            Assert.IsNotNull(menuUi.LeaderboardPlayerNameInputField);
            Assert.AreEqual("Bạn", menuUi.CurrentPlayerName);

            // Set custom in-game name via Lobby UI -> propagates to GameManager, save data, PlayerDriver, and Leaderboard input
            Assert.IsTrue(menuUi.SetPlayerNameFromLobby("  Quang Huy  "));
            Assert.AreEqual("Quang Huy", menuUi.CurrentPlayerName);
            Assert.AreEqual("Quang Huy", gm.PlayerName);
            Assert.AreEqual("Quang Huy", playerDriver.DriverName);
            Assert.AreEqual("Quang Huy", menuUi.PlayerNameInputField.text);
            Assert.AreEqual("Quang Huy", menuUi.LeaderboardPlayerNameInputField.text);

            // Finish a Classic race -> recorded under custom name and visible in Leaderboard modal
            gm.SetGameMode(GameModeType.ClassicRace);
            gm.StartRace();
            gm.TransitionTo(GameFlowState.Racing);

            RacerProgress prog = lapMgr.GetProgress(playerCar);
            MethodInfo completeLap = typeof(RacerProgress).GetMethod("CompleteLap", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo markFinished = typeof(RacerProgress).GetMethod("MarkFinished", BindingFlags.Instance | BindingFlags.NonPublic);
            completeLap.Invoke(prog, new object[] { 35.0f });
            markFinished.Invoke(prog, new object[] { 1, 35.0f });
            gm.TransitionToStrict(GameFlowState.Finished);

            menuUi.OpenLeaderboardModal();
            menuUi.SelectLeaderboardMode(LeaderboardMode.ClassicRace);
            menuUi.SelectLeaderboardMap("city_morning");
            Assert.AreEqual(1, menuUi.LeaderboardRowCount);
            StringAssert.Contains("Quang Huy", menuUi.GetLeaderboardRowText(0));

            // Reloading upgrade system from storage retains the custom player name
            var reloadedUpg = new CarUpgradeSystem(storage, codec, savePath, VehicleStats.Default);
            Assert.IsTrue(reloadedUpg.LoadStrict());
            Assert.AreEqual("Quang Huy", reloadedUpg.PlayerName);

            // ResetSaveData reverts active player name to default "Bạn"
            gm.ResetSaveData();
            Assert.AreEqual("Bạn", gm.PlayerName);
            Assert.AreEqual("Bạn", playerDriver.DriverName);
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
