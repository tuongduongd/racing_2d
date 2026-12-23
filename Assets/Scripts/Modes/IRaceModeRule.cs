namespace RacingGame
{
    /// <summary>
    /// Behavioral GoF Strategy contract defining win/loss conditions, per-tick progression,
    /// and reward calculation for a racing game mode without bloating GameManager.
    /// </summary>
    public interface IRaceModeRule
    {
        GameModeType ModeType { get; }
        void Initialize(GameManager gm, WaypointTrack track, Car playerCar);
        void Tick(float dt);
        bool IsRaceEnded { get; }
        bool IsPlayerVictory { get; }
        bool IsPlayerWrecked { get; }
        int CalculateRewardMoney(float mapRewardMultiplier);
        void Reset();
        void UnbindEvents();
    }
}
