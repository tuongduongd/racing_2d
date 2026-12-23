using System;

namespace RacingGame
{
    /// <summary>
    /// Pure C# domain model encapsulating vehicle durability (0 <= Current <= Max, Max >= 20),
    /// critical-damage threshold, wreck state, and Observer events (zero UnityEngine dependency).
    /// </summary>
    public sealed class VehicleDurabilityModel
    {
        public const float DefaultMaxDurability = PureVehicleStats.DefaultMaxDurability;
        public const float MinMaxDurability = PureVehicleStats.MinMaxDurability;
        public const float CriticalThresholdNormalized = 0.30f;

        public float Max { get; private set; }
        public float Current { get; private set; }
        public float Normalized => Max > 0f ? CoreMath.Clamp01(Current / Max) : 0f;
        public bool IsCritical => Normalized < CriticalThresholdNormalized;
        public bool IsWrecked => Current <= 0f;

        public event Action<float, float> DurabilityChanged;
        public event Action VehicleWrecked;

        public VehicleDurabilityModel(float maxDurability = DefaultMaxDurability)
        {
            Max = SanitizeMax(maxDurability);
            Current = Max;
        }

        public void ConfigureMax(float newMaxDurability, bool resetCurrentToMax = false)
        {
            float prevMax = Max;
            float prevCurrent = Current;

            Max = SanitizeMax(newMaxDurability);
            Current = resetCurrentToMax
                ? Max
                : CoreMath.Clamp(Current, 0f, Max);

            if (CoreMath.Abs(Max - prevMax) > 0.0001f || CoreMath.Abs(Current - prevCurrent) > 0.0001f)
            {
                DurabilityChanged?.Invoke(Current, Max);
            }
        }

        public bool ApplyDamage(float amount)
        {
            if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount) || IsWrecked)
            {
                return false;
            }

            bool wasWrecked = IsWrecked;
            Current = CoreMath.Clamp(Current - amount, 0f, Max);
            DurabilityChanged?.Invoke(Current, Max);

            if (!wasWrecked && IsWrecked)
            {
                VehicleWrecked?.Invoke();
            }

            return true;
        }

        public bool Repair(float amount)
        {
            if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount))
            {
                return false;
            }

            float prevCurrent = Current;
            Current = CoreMath.Clamp(Current + amount, 0f, Max);
            if (CoreMath.Abs(Current - prevCurrent) <= 0.0001f)
            {
                return false;
            }

            DurabilityChanged?.Invoke(Current, Max);
            return true;
        }

        public void ResetFull()
        {
            float prevCurrent = Current;
            Current = Max;
            if (CoreMath.Abs(Current - prevCurrent) > 0.0001f)
            {
                DurabilityChanged?.Invoke(Current, Max);
            }
        }

        public void RestoreState(float currentDurability, float maxDurability = -1f, bool isWreckedFlag = false)
        {
            if (maxDurability > 0f && !float.IsNaN(maxDurability) && !float.IsInfinity(maxDurability))
            {
                Max = SanitizeMax(maxDurability);
            }

            if (float.IsNaN(currentDurability) || float.IsInfinity(currentDurability))
            {
                Current = isWreckedFlag ? 0f : Max;
            }
            else if (!isWreckedFlag && currentDurability <= 0f)
            {
                // Backwards compatibility for legacy mid-race saves lacking durability fields.
                Current = Max;
            }
            else
            {
                Current = CoreMath.Clamp(currentDurability, 0f, Max);
            }

            DurabilityChanged?.Invoke(Current, Max);
        }

        private static float SanitizeMax(float rawMax)
        {
            if (float.IsNaN(rawMax) || float.IsInfinity(rawMax) || CoreMath.Abs(rawMax) < 0.0001f)
            {
                return DefaultMaxDurability;
            }
            return CoreMath.Max(MinMaxDurability, rawMax);
        }
    }
}
