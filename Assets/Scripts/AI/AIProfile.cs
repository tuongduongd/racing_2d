using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// ScriptableObject defining AI driving difficulty parameters
    /// (speed limits, cornering smoothness, throttle control, and steering noise).
    /// </summary>
    [CreateAssetMenu(fileName = "AIProfile", menuName = "RacingGame/AI Profile")]
    public class AIProfile : ScriptableObject
    {
        [Header("Difficulty")]
        [SerializeField] private DifficultyLevel difficulty = DifficultyLevel.Normal;

        [Header("Speed & Cornering")]
        [Range(0.4f, 1.0f)]
        [SerializeField] private float skillLevel = 0.82f;

        [Range(0.5f, 1.35f)]
        [SerializeField] private float topSpeedFactor = 0.90f;

        [Min(5f)]
        [SerializeField] private float minCornerSpeed = 22f;

        [Range(0.5f, 1.4f)]
        [SerializeField] private float cornerBrakeAggression = 0.92f;

        [Range(0.5f, 1.30f)]
        [SerializeField] private float throttleScale = 0.94f;

        [Header("Steering Variation")]
        [Range(0f, 0.35f)]
        [SerializeField] private float noiseAmplitude = 0.08f;

        [Range(0.1f, 3.0f)]
        [SerializeField] private float noiseFrequency = 0.70f;

        [Header("Tactical Racecraft & Competitive Scaling")]
        [Range(0f, 1f)]
        [SerializeField] private float defensiveBlockStrength = 0.50f;

        [Range(0f, 1f)]
        [SerializeField] private float combatAggression = 0.45f;

        [Range(0f, 1f)]
        [SerializeField] private float rubberBandStrength = 0.30f;

        [Range(0f, 0.25f)]
        [SerializeField] private float draftBoostFactor = 0.10f;

        [Range(0f, 1f)]
        [SerializeField] private float obstacleAwareness = 0.80f;

        [Range(0.75f, 1.35f)]
        [SerializeField] private float vehicleSpeedScale = 1.00f;

        [Range(0.75f, 1.40f)]
        [SerializeField] private float vehicleAccelScale = 1.00f;

        [Range(0.85f, 1.40f)]
        [SerializeField] private float vehicleHandlingScale = 1.10f;

        public DifficultyLevel Difficulty => difficulty;
        public float SkillLevel => skillLevel;
        public float TopSpeedFactor => topSpeedFactor;
        public float MinCornerSpeed => minCornerSpeed;
        public float CornerBrakeAggression => cornerBrakeAggression;
        public float ThrottleScale => throttleScale;
        public float NoiseAmplitude => noiseAmplitude;
        public float NoiseFrequency => noiseFrequency;
        public float DefensiveBlockStrength => defensiveBlockStrength;
        public float CombatAggression => combatAggression;
        public float RubberBandStrength => rubberBandStrength;
        public float DraftBoostFactor => draftBoostFactor;
        public float ObstacleAwareness => obstacleAwareness;
        public float VehicleSpeedScale => vehicleSpeedScale;
        public float VehicleAccelScale => vehicleAccelScale;
        public float VehicleHandlingScale => vehicleHandlingScale;

        public void ConfigureValues(
            DifficultyLevel difficultyLevel,
            float newSkillLevel,
            float newTopSpeedFactor,
            float newMinCornerSpeed,
            float newCornerBrakeAggression,
            float newThrottleScale,
            float newNoiseAmplitude,
            float newNoiseFrequency)
        {
            difficulty = difficultyLevel;
            skillLevel = newSkillLevel;
            topSpeedFactor = newTopSpeedFactor;
            minCornerSpeed = newMinCornerSpeed;
            cornerBrakeAggression = newCornerBrakeAggression;
            throttleScale = newThrottleScale;
            noiseAmplitude = newNoiseAmplitude;
            noiseFrequency = newNoiseFrequency;
            ClampValues();
        }

        public void ConfigureTactics(
            float newDefensiveBlockStrength,
            float newCombatAggression,
            float newRubberBandStrength,
            float newDraftBoostFactor,
            float newObstacleAwareness,
            float newVehicleSpeedScale,
            float newVehicleAccelScale,
            float newVehicleHandlingScale)
        {
            defensiveBlockStrength = newDefensiveBlockStrength;
            combatAggression = newCombatAggression;
            rubberBandStrength = newRubberBandStrength;
            draftBoostFactor = newDraftBoostFactor;
            obstacleAwareness = newObstacleAwareness;
            vehicleSpeedScale = newVehicleSpeedScale;
            vehicleAccelScale = newVehicleAccelScale;
            vehicleHandlingScale = newVehicleHandlingScale;
            ClampValues();
        }

        /// <summary>
        /// Creates a runtime fallback AIProfile when no ScriptableObject asset is assigned.
        /// </summary>
        public static AIProfile CreateDefault(DifficultyLevel level)
        {
            AIProfile profile = CreateInstance<AIProfile>();
            profile.name = $"AIProfile_{level}_Runtime";

            switch (level)
            {
                case DifficultyLevel.Easy:
                    profile.ConfigureValues(
                        DifficultyLevel.Easy,
                        newSkillLevel: 0.68f,
                        newTopSpeedFactor: 0.88f,
                        newMinCornerSpeed: 20f,
                        newCornerBrakeAggression: 1.05f,
                        newThrottleScale: 0.90f,
                        newNoiseAmplitude: 0.11f,
                        newNoiseFrequency: 0.80f);
                    profile.ConfigureTactics(
                        newDefensiveBlockStrength: 0.15f,
                        newCombatAggression: 0.15f,
                        newRubberBandStrength: 0.12f,
                        newDraftBoostFactor: 0.05f,
                        newObstacleAwareness: 0.55f,
                        newVehicleSpeedScale: 0.92f,
                        newVehicleAccelScale: 0.94f,
                        newVehicleHandlingScale: 1.00f);
                    break;

                case DifficultyLevel.Hard:
                    profile.ConfigureValues(
                        DifficultyLevel.Hard,
                        newSkillLevel: 0.99f,
                        newTopSpeedFactor: 1.18f,
                        newMinCornerSpeed: 38f,
                        newCornerBrakeAggression: 0.58f,
                        newThrottleScale: 1.18f,
                        newNoiseAmplitude: 0.015f,
                        newNoiseFrequency: 0.40f);
                    profile.ConfigureTactics(
                        newDefensiveBlockStrength: 0.95f,
                        newCombatAggression: 0.90f,
                        newRubberBandStrength: 0.58f,
                        newDraftBoostFactor: 0.15f,
                        newObstacleAwareness: 1.00f,
                        newVehicleSpeedScale: 1.10f,
                        newVehicleAccelScale: 1.16f,
                        newVehicleHandlingScale: 1.28f);
                    break;

                default:
                    profile.ConfigureValues(
                        DifficultyLevel.Normal,
                        newSkillLevel: 0.88f,
                        newTopSpeedFactor: 1.04f,
                        newMinCornerSpeed: 30f,
                        newCornerBrakeAggression: 0.78f,
                        newThrottleScale: 1.06f,
                        newNoiseAmplitude: 0.05f,
                        newNoiseFrequency: 0.60f);
                    profile.ConfigureTactics(
                        newDefensiveBlockStrength: 0.60f,
                        newCombatAggression: 0.55f,
                        newRubberBandStrength: 0.38f,
                        newDraftBoostFactor: 0.10f,
                        newObstacleAwareness: 0.85f,
                        newVehicleSpeedScale: 1.02f,
                        newVehicleAccelScale: 1.06f,
                        newVehicleHandlingScale: 1.15f);
                    break;
            }

            return profile;
        }

        private void OnValidate()
        {
            ClampValues();
        }

        private void ClampValues()
        {
            skillLevel = Mathf.Clamp(skillLevel, 0.4f, 1.0f);
            topSpeedFactor = Mathf.Clamp(topSpeedFactor, 0.5f, 1.35f);
            minCornerSpeed = Mathf.Max(5f, minCornerSpeed);
            cornerBrakeAggression = Mathf.Clamp(cornerBrakeAggression, 0.5f, 1.4f);
            throttleScale = Mathf.Clamp(throttleScale, 0.5f, 1.30f);
            noiseAmplitude = Mathf.Clamp(noiseAmplitude, 0f, 0.35f);
            noiseFrequency = Mathf.Clamp(noiseFrequency, 0.1f, 3.0f);
            defensiveBlockStrength = Mathf.Clamp01(defensiveBlockStrength);
            combatAggression = Mathf.Clamp01(combatAggression);
            rubberBandStrength = Mathf.Clamp01(rubberBandStrength);
            draftBoostFactor = Mathf.Clamp(draftBoostFactor, 0f, 0.25f);
            obstacleAwareness = Mathf.Clamp01(obstacleAwareness);
            vehicleSpeedScale = Mathf.Clamp(vehicleSpeedScale, 0.75f, 1.35f);
            vehicleAccelScale = Mathf.Clamp(vehicleAccelScale, 0.75f, 1.40f);
            vehicleHandlingScale = Mathf.Clamp(vehicleHandlingScale, 0.85f, 1.40f);
        }
    }
}
