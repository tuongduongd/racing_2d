using System;

namespace RacingGame
{
    /// <summary>
    /// Persistent leaderboard entry recorded upon completing a Classic or Wanted Pursuit run.
    /// Preserves legacy fields for 100% backwards compatibility with racing2d_save.json.
    /// </summary>
    [Serializable]
    public class HighScoreEntry
    {
        public string mapId = string.Empty;
        public string racerName = "Bạn";
        public float finishTime;
        public int totalLaps = 3;
        public string difficulty = "Normal";
        public string recordedAtUtc = string.Empty;

        public int modeType;
        public float bestLapTime;
        public int finishPosition;
        public string grade = "C";
        public float distanceSurvivedMeters;
        public float survivalTimeSeconds;
        public int maxWantedStars;
        public int policeKicksCount;
        public string entryId = string.Empty;
    }
}
