namespace RacingGame
{
    /// <summary>
    /// Value object describing the player's career Shipper rank tier and progress toward next tier.
    /// </summary>
    public readonly struct ShipperRankInfo
    {
        public int TierIndex { get; }
        public string Title { get; }
        public int CareerPoints { get; }
        public int NextTierPoints { get; }
        public float ProgressToNextTier { get; }

        public ShipperRankInfo(
            int tierIndex,
            string title,
            int careerPoints,
            int nextTierPoints,
            float progressToNextTier)
        {
            TierIndex = tierIndex;
            Title = title ?? "Tân Binh";
            CareerPoints = CoreMath.Max(0, careerPoints);
            NextTierPoints = CoreMath.Max(0, nextTierPoints);
            ProgressToNextTier = CoreMath.Clamp01(progressToNextTier);
        }
    }

    /// <summary>
    /// Pure C# evaluator for per-race performance grades (S/A/B/C) and career Shipper rank tiers.
    /// </summary>
    public static class ShipperRankCalculator
    {
        public const int Tier1Threshold = 300;
        public const int Tier2Threshold = 900;
        public const int Tier3Threshold = 2000;

        public static string CalculateClassicGrade(
            int finishPosition,
            float totalTime,
            int totalLaps,
            DifficultyLevel difficulty)
        {
            if (finishPosition <= 0 || totalTime <= 0f || float.IsNaN(totalTime) || float.IsInfinity(totalTime))
            {
                return "C";
            }

            float avgLap = totalTime / CoreMath.Max(1, totalLaps);
            if (finishPosition == 1)
            {
                bool sQualified = avgLap <= 42f || (difficulty == DifficultyLevel.Hard && avgLap <= 50f);
                return sQualified ? "S" : "A";
            }

            if (finishPosition == 2)
            {
                return avgLap <= 45f ? "A" : "B";
            }

            if (finishPosition == 3)
            {
                return "B";
            }

            return "C";
        }

        public static string CalculatePursuitGrade(
            float distanceSurvivedMeters,
            int maxWantedStars,
            int policeKicksCount)
        {
            if (float.IsNaN(distanceSurvivedMeters) || float.IsInfinity(distanceSurvivedMeters) || distanceSurvivedMeters < 0f)
            {
                distanceSurvivedMeters = 0f;
            }

            if (distanceSurvivedMeters >= 1500f || (maxWantedStars >= 3 && policeKicksCount >= 3))
            {
                return "S";
            }

            if (distanceSurvivedMeters >= 800f || maxWantedStars >= 2)
            {
                return "A";
            }

            if (distanceSurvivedMeters >= 300f || policeKicksCount >= 1)
            {
                return "B";
            }

            return "C";
        }

        public static ShipperRankInfo CalculateCareerRank(
            int racesWon,
            int racesPlayed,
            int totalRecordsCount,
            int sGradeCount,
            float bestPursuitDistanceMeters = 0f)
        {
            float safeDist = (float.IsNaN(bestPursuitDistanceMeters) || float.IsInfinity(bestPursuitDistanceMeters))
                ? 0f
                : CoreMath.Max(0f, bestPursuitDistanceMeters);

            int points =
                CoreMath.Max(0, racesWon) * 120 +
                CoreMath.Max(0, racesPlayed) * 20 +
                CoreMath.Max(0, totalRecordsCount) * 40 +
                CoreMath.Max(0, sGradeCount) * 100 +
                CoreMath.RoundToInt(safeDist * 0.1f);

            if (points < Tier1Threshold)
            {
                return new ShipperRankInfo(
                    0,
                    "Tân Binh",
                    points,
                    Tier1Threshold,
                    points / (float)Tier1Threshold);
            }

            if (points < Tier2Threshold)
            {
                return new ShipperRankInfo(
                    1,
                    "Giao Nhanh",
                    points,
                    Tier2Threshold,
                    (points - Tier1Threshold) / (float)(Tier2Threshold - Tier1Threshold));
            }

            if (points < Tier3Threshold)
            {
                return new ShipperRankInfo(
                    2,
                    "Chiến Thần Phố Đêm",
                    points,
                    Tier3Threshold,
                    (points - Tier2Threshold) / (float)(Tier3Threshold - Tier2Threshold));
            }

            return new ShipperRankInfo(
                3,
                "Huyền Thoại Shipper",
                points,
                Tier3Threshold,
                1f);
        }
    }
}
