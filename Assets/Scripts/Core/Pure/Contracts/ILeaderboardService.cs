using System.Collections.Generic;

namespace RacingGame
{
    /// <summary>
    /// Pure Core leaderboard mode selector decoupled from Unity-layer GameModeType.
    /// </summary>
    public enum LeaderboardMode
    {
        ClassicRace = 0,
        WantedPursuit = 1
    }

    /// <summary>
    /// Result metadata returned after submitting a completed run to ILeaderboardService.
    /// </summary>
    public readonly struct LeaderboardRecordResult
    {
        public bool Recorded { get; }
        public bool IsNewRecord { get; }
        public int Rank { get; }
        public string Grade { get; }
        public string EntryId { get; }
        public HighScoreEntry Entry { get; }

        public LeaderboardRecordResult(
            bool recorded,
            bool isNewRecord,
            int rank,
            string grade,
            string entryId,
            HighScoreEntry entry)
        {
            Recorded = recorded;
            IsNewRecord = isNewRecord;
            Rank = rank;
            Grade = grade ?? "C";
            EntryId = entryId ?? string.Empty;
            Entry = entry;
        }
    }

    /// <summary>
    /// DIP contract for mode-separated Top-10 per-map leaderboards and career statistics.
    /// </summary>
    public interface ILeaderboardService
    {
        string SaveFilePath { get; }
        string LatestEntryId { get; }
        int TotalRecordedRaces { get; }
        int TotalSGradeCount { get; }
        float BestPursuitDistanceMeters { get; }

        LeaderboardRecordResult RecordClassicResult(
            string mapId,
            string racerName,
            float totalTime,
            float bestLapTime,
            int finishPosition,
            int totalLaps,
            DifficultyLevel difficulty);

        LeaderboardRecordResult RecordPursuitResult(
            string mapId,
            string racerName,
            float distanceSurvivedMeters,
            float survivalTimeSeconds,
            int maxWantedStars,
            int policeKicksCount,
            DifficultyLevel difficulty);

        IReadOnlyList<HighScoreEntry> GetTopEntries(
            LeaderboardMode mode,
            string mapId = null,
            int maxCount = 10);

        bool Load();
        bool LoadStrict();
        void Save();
        void ClearAll();
    }
}
