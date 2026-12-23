using System;
using System.Collections.Generic;

namespace RacingGame
{
    /// <summary>
    /// Persistent DTO storing Classic Race and Wanted Pursuit Top-10 per-map leaderboards.
    /// </summary>
    [Serializable]
    public class LeaderboardSaveData
    {
        public List<HighScoreEntry> classicEntries = new List<HighScoreEntry>();
        public List<HighScoreEntry> pursuitEntries = new List<HighScoreEntry>();
        public string latestEntryId = string.Empty;
    }

    /// <summary>
    /// Ranking comparer for Classic Race records: ascending total finish time,
    /// then ascending best lap time (> 0 preferred), then oldest timestamp first.
    /// </summary>
    public sealed class ClassicLeaderboardComparer : IComparer<HighScoreEntry>
    {
        public int Compare(HighScoreEntry a, HighScoreEntry b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            int byTime = a.finishTime.CompareTo(b.finishTime);
            if (byTime != 0) return byTime;

            bool aHasBest = a.bestLapTime > 0f;
            bool bHasBest = b.bestLapTime > 0f;
            if (aHasBest && bHasBest)
            {
                int byBest = a.bestLapTime.CompareTo(b.bestLapTime);
                if (byBest != 0) return byBest;
            }
            else if (aHasBest != bHasBest)
            {
                return aHasBest ? -1 : 1;
            }

            return string.CompareOrdinal(a.recordedAtUtc ?? string.Empty, b.recordedAtUtc ?? string.Empty);
        }
    }

    /// <summary>
    /// Ranking comparer for Wanted Pursuit records: descending distance survived,
    /// then descending max wanted stars, then descending police kicks, then survival time.
    /// </summary>
    public sealed class PursuitLeaderboardComparer : IComparer<HighScoreEntry>
    {
        public int Compare(HighScoreEntry a, HighScoreEntry b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            int byDist = b.distanceSurvivedMeters.CompareTo(a.distanceSurvivedMeters);
            if (byDist != 0) return byDist;

            int byStars = b.maxWantedStars.CompareTo(a.maxWantedStars);
            if (byStars != 0) return byStars;

            int byKicks = b.policeKicksCount.CompareTo(a.policeKicksCount);
            if (byKicks != 0) return byKicks;

            return b.survivalTimeSeconds.CompareTo(a.survivalTimeSeconds);
        }
    }

    /// <summary>
    /// Pure C# leaderboard persistence and Top-10 per-map manager communicating strictly
    /// through ISaveStorage and IJsonCodec (DIP, zero UnityEngine references).
    /// </summary>
    public sealed class LeaderboardService : ILeaderboardService
    {
        public const int MaxEntriesPerMap = 10;

        private static readonly ClassicLeaderboardComparer ClassicComparer = new ClassicLeaderboardComparer();
        private static readonly PursuitLeaderboardComparer PursuitComparer = new PursuitLeaderboardComparer();

        private readonly ISaveStorage _storage;
        private readonly IJsonCodec _jsonCodec;
        private readonly string _saveFilePath;
        private readonly Action<string> _warningLogger;

        private LeaderboardSaveData _data = new LeaderboardSaveData();

        public string SaveFilePath => _saveFilePath;
        public string LatestEntryId => _data.latestEntryId ?? string.Empty;

        public int TotalRecordedRaces =>
            (_data.classicEntries != null ? _data.classicEntries.Count : 0) +
            (_data.pursuitEntries != null ? _data.pursuitEntries.Count : 0);

        public int TotalSGradeCount
        {
            get
            {
                int count = 0;
                if (_data.classicEntries != null)
                {
                    for (int i = 0; i < _data.classicEntries.Count; i++)
                    {
                        if (string.Equals(_data.classicEntries[i]?.grade, "S", StringComparison.OrdinalIgnoreCase))
                        {
                            count++;
                        }
                    }
                }
                if (_data.pursuitEntries != null)
                {
                    for (int i = 0; i < _data.pursuitEntries.Count; i++)
                    {
                        if (string.Equals(_data.pursuitEntries[i]?.grade, "S", StringComparison.OrdinalIgnoreCase))
                        {
                            count++;
                        }
                    }
                }
                return count;
            }
        }

        public float BestPursuitDistanceMeters
        {
            get
            {
                float best = 0f;
                if (_data.pursuitEntries == null) return 0f;
                for (int i = 0; i < _data.pursuitEntries.Count; i++)
                {
                    HighScoreEntry entry = _data.pursuitEntries[i];
                    if (entry != null && entry.distanceSurvivedMeters > best)
                    {
                        best = entry.distanceSurvivedMeters;
                    }
                }
                return best;
            }
        }

        public LeaderboardService(
            ISaveStorage storage,
            IJsonCodec jsonCodec,
            string saveFilePath,
            Action<string> warningLogger = null)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _jsonCodec = jsonCodec ?? throw new ArgumentNullException(nameof(jsonCodec));
            _saveFilePath = saveFilePath ?? string.Empty;
            _warningLogger = warningLogger;
        }

        public LeaderboardRecordResult RecordClassicResult(
            string mapId,
            string racerName,
            float totalTime,
            float bestLapTime,
            int finishPosition,
            int totalLaps,
            DifficultyLevel difficulty)
        {
            if (string.IsNullOrWhiteSpace(mapId) ||
                totalTime <= 0f ||
                float.IsNaN(totalTime) ||
                float.IsInfinity(totalTime))
            {
                return default;
            }

            string cleanMap = mapId.Trim();
            string cleanName = ProgressionRuleEngine.SanitizePlayerName(racerName);
            float safeBestLap = (bestLapTime > 0f && !float.IsNaN(bestLapTime) && !float.IsInfinity(bestLapTime))
                ? bestLapTime
                : 0f;
            int safeLaps = CoreMath.Max(1, totalLaps);
            int safePos = CoreMath.Max(1, finishPosition);
            string grade = ShipperRankCalculator.CalculateClassicGrade(safePos, totalTime, safeLaps, difficulty);
            string id = Guid.NewGuid().ToString("N");

            var entry = new HighScoreEntry
            {
                mapId = cleanMap,
                racerName = cleanName,
                finishTime = totalTime,
                totalLaps = safeLaps,
                difficulty = difficulty.ToString(),
                recordedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                modeType = (int)LeaderboardMode.ClassicRace,
                bestLapTime = safeBestLap,
                finishPosition = safePos,
                grade = grade,
                entryId = id
            };

            _data.classicEntries ??= new List<HighScoreEntry>();
            return InsertAndTrimForMap(_data.classicEntries, entry, ClassicComparer);
        }

        public LeaderboardRecordResult RecordPursuitResult(
            string mapId,
            string racerName,
            float distanceSurvivedMeters,
            float survivalTimeSeconds,
            int maxWantedStars,
            int policeKicksCount,
            DifficultyLevel difficulty)
        {
            if (string.IsNullOrWhiteSpace(mapId) ||
                float.IsNaN(distanceSurvivedMeters) ||
                float.IsInfinity(distanceSurvivedMeters) ||
                distanceSurvivedMeters < 0f ||
                (distanceSurvivedMeters <= 0f && survivalTimeSeconds <= 0f))
            {
                return default;
            }

            string cleanMap = mapId.Trim();
            string cleanName = ProgressionRuleEngine.SanitizePlayerName(racerName);
            float safeTime = (!float.IsNaN(survivalTimeSeconds) && !float.IsInfinity(survivalTimeSeconds))
                ? CoreMath.Max(0f, survivalTimeSeconds)
                : 0f;
            int safeStars = CoreMath.Clamp(maxWantedStars, 1, 3);
            int safeKicks = CoreMath.Max(0, policeKicksCount);
            string grade = ShipperRankCalculator.CalculatePursuitGrade(distanceSurvivedMeters, safeStars, safeKicks);
            string id = Guid.NewGuid().ToString("N");

            var entry = new HighScoreEntry
            {
                mapId = cleanMap,
                racerName = cleanName,
                finishTime = safeTime,
                totalLaps = 0,
                difficulty = difficulty.ToString(),
                recordedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                modeType = (int)LeaderboardMode.WantedPursuit,
                grade = grade,
                distanceSurvivedMeters = distanceSurvivedMeters,
                survivalTimeSeconds = safeTime,
                maxWantedStars = safeStars,
                policeKicksCount = safeKicks,
                entryId = id
            };

            _data.pursuitEntries ??= new List<HighScoreEntry>();
            return InsertAndTrimForMap(_data.pursuitEntries, entry, PursuitComparer);
        }

        public IReadOnlyList<HighScoreEntry> GetTopEntries(
            LeaderboardMode mode,
            string mapId = null,
            int maxCount = MaxEntriesPerMap)
        {
            int limit = CoreMath.Clamp(maxCount, 1, 100);
            List<HighScoreEntry> source = mode == LeaderboardMode.WantedPursuit
                ? _data.pursuitEntries
                : _data.classicEntries;
            IComparer<HighScoreEntry> comparer = mode == LeaderboardMode.WantedPursuit
                ? (IComparer<HighScoreEntry>)PursuitComparer
                : ClassicComparer;

            var result = new List<HighScoreEntry>();
            if (source == null) return result;

            string filter = string.IsNullOrWhiteSpace(mapId) ? null : mapId.Trim();
            for (int i = 0; i < source.Count; i++)
            {
                HighScoreEntry entry = source[i];
                if (!IsValidEntryForMode(entry, mode)) continue;
                if (filter != null && !string.Equals(entry.mapId, filter, StringComparison.OrdinalIgnoreCase)) continue;
                result.Add(entry);
            }

            result.Sort(comparer);
            if (result.Count > limit)
            {
                result.RemoveRange(limit, result.Count - limit);
            }
            return result;
        }

        public void Save()
        {
            if (string.IsNullOrEmpty(_saveFilePath)) return;
            string json = _jsonCodec.Serialize(_data, true);
            _storage.WriteAllText(_saveFilePath, json);
        }

        public bool Load()
        {
            if (string.IsNullOrEmpty(_saveFilePath) || !_storage.Exists(_saveFilePath))
            {
                _data = new LeaderboardSaveData();
                return false;
            }

            try
            {
                return LoadStrict();
            }
            catch (SaveDataCorruptedException ex)
            {
                _warningLogger?.Invoke($"[LeaderboardService] Corrupted leaderboard file handled safely: {ex.Message}");
            }
            catch (Exception ex)
            {
                _warningLogger?.Invoke($"[LeaderboardService] Failed to load leaderboard file: {ex.Message}");
            }

            _data = new LeaderboardSaveData();
            return false;
        }

        public bool LoadStrict()
        {
            if (string.IsNullOrEmpty(_saveFilePath) || !_storage.Exists(_saveFilePath))
            {
                throw new SaveDataCorruptedException(_saveFilePath, "Leaderboard file path is empty or file does not exist.");
            }

            string json = _storage.ReadAllText(_saveFilePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new SaveDataCorruptedException(_saveFilePath, "Leaderboard file is empty.");
            }

            LeaderboardSaveData loaded = _jsonCodec.Deserialize<LeaderboardSaveData>(json);
            if (loaded == null)
            {
                throw new SaveDataCorruptedException(_saveFilePath, "Deserialized leaderboard payload was null.");
            }

            _data = loaded;
            SanitizeLoadedData();
            return true;
        }

        public void ClearAll()
        {
            _data = new LeaderboardSaveData();
            if (!string.IsNullOrEmpty(_saveFilePath))
            {
                Save();
            }
        }

        private LeaderboardRecordResult InsertAndTrimForMap(
            List<HighScoreEntry> list,
            HighScoreEntry newEntry,
            IComparer<HighScoreEntry> comparer)
        {
            list.Add(newEntry);

            var mapEntries = new List<HighScoreEntry>();
            for (int i = 0; i < list.Count; i++)
            {
                HighScoreEntry item = list[i];
                if (item != null && string.Equals(item.mapId, newEntry.mapId, StringComparison.OrdinalIgnoreCase))
                {
                    mapEntries.Add(item);
                }
            }

            mapEntries.Sort(comparer);

            int zeroBasedRank = -1;
            for (int i = 0; i < mapEntries.Count; i++)
            {
                if (ReferenceEquals(mapEntries[i], newEntry) ||
                    string.Equals(mapEntries[i].entryId, newEntry.entryId, StringComparison.Ordinal))
                {
                    zeroBasedRank = i;
                    break;
                }
            }

            if (mapEntries.Count > MaxEntriesPerMap)
            {
                for (int i = MaxEntriesPerMap; i < mapEntries.Count; i++)
                {
                    list.Remove(mapEntries[i]);
                }
            }

            bool madeTop10 = zeroBasedRank >= 0 && zeroBasedRank < MaxEntriesPerMap;
            int rank = madeTop10 ? zeroBasedRank + 1 : 0;
            bool isNewRecord = rank == 1;

            if (madeTop10)
            {
                _data.latestEntryId = newEntry.entryId;
                Save();
            }

            return new LeaderboardRecordResult(
                recorded: true,
                isNewRecord: isNewRecord,
                rank: rank,
                grade: newEntry.grade,
                entryId: newEntry.entryId,
                entry: newEntry);
        }

        private void SanitizeLoadedData()
        {
            _data.classicEntries ??= new List<HighScoreEntry>();
            _data.pursuitEntries ??= new List<HighScoreEntry>();
            _data.latestEntryId = string.IsNullOrWhiteSpace(_data.latestEntryId)
                ? string.Empty
                : _data.latestEntryId.Trim();

            SanitizeAndTrimList(_data.classicEntries, LeaderboardMode.ClassicRace, ClassicComparer);
            SanitizeAndTrimList(_data.pursuitEntries, LeaderboardMode.WantedPursuit, PursuitComparer);
        }

        private static void SanitizeAndTrimList(
            List<HighScoreEntry> list,
            LeaderboardMode mode,
            IComparer<HighScoreEntry> comparer)
        {
            var byMap = new Dictionary<string, List<HighScoreEntry>>(StringComparer.OrdinalIgnoreCase);

            for (int i = list.Count - 1; i >= 0; i--)
            {
                HighScoreEntry entry = list[i];
                if (!IsValidEntryForMode(entry, mode))
                {
                    list.RemoveAt(i);
                    continue;
                }

                entry.mapId = entry.mapId.Trim();
                entry.modeType = (int)mode;
                entry.racerName = ProgressionRuleEngine.SanitizePlayerName(entry.racerName);
                if (string.IsNullOrWhiteSpace(entry.grade)) entry.grade = "C";
                if (string.IsNullOrWhiteSpace(entry.entryId)) entry.entryId = Guid.NewGuid().ToString("N");

                if (!byMap.TryGetValue(entry.mapId, out List<HighScoreEntry> mapGroup))
                {
                    mapGroup = new List<HighScoreEntry>();
                    byMap[entry.mapId] = mapGroup;
                }
                mapGroup.Add(entry);
            }

            foreach (KeyValuePair<string, List<HighScoreEntry>> kv in byMap)
            {
                List<HighScoreEntry> group = kv.Value;
                group.Sort(comparer);
                if (group.Count > MaxEntriesPerMap)
                {
                    for (int i = MaxEntriesPerMap; i < group.Count; i++)
                    {
                        list.Remove(group[i]);
                    }
                }
            }
        }

        private static bool IsValidEntryForMode(HighScoreEntry entry, LeaderboardMode mode)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.mapId)) return false;
            if (mode == LeaderboardMode.ClassicRace)
            {
                return entry.finishTime > 0f && !float.IsNaN(entry.finishTime) && !float.IsInfinity(entry.finishTime);
            }
            return (entry.distanceSurvivedMeters > 0f || entry.survivalTimeSeconds > 0f) &&
                   !float.IsNaN(entry.distanceSurvivedMeters) &&
                   !float.IsInfinity(entry.distanceSurvivedMeters);
        }
    }
}
