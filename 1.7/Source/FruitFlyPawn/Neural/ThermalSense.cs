using System;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn.Neural
{
    /// <summary>
    /// Temperature relative to this pawn's current stats, including apparel.
    /// Positive offsets mean too hot, negative offsets mean too cold.
    /// </summary>
    internal readonly struct ThermalSense
    {
        private const float SearchRadius = 12f;
        private readonly FloatRange comfort;
        private readonly float offset;

        public readonly float Pressure;
        public readonly float Alarm;
        public bool TooHot => offset > 0f;
        public bool TooCold => offset < 0f;

        public ThermalSense(Pawn pawn)
        {
            comfort = GenTemperature.ComfortableTemperatureRange(pawn);
            float ambient = pawn.AmbientTemperature;
            offset = Offset(ambient, comfort);
            if (offset == 0f)
                return;

            // Fade phototaxis across the gap from comfortable to unsafe.
            var safe = GenTemperature.SafeTemperatureRange(pawn);
            float margin = Math.Max(1f, TooHot ? safe.max - comfort.max : comfort.min - safe.min);
            Pressure = Math.Min(1f, Math.Abs(offset) / margin);
            Alarm = Math.Min(1f, Math.Abs(Offset(ambient, safe)) / margin);
        }

        private static float Offset(float temperature, FloatRange range) =>
            temperature - Math.Clamp(temperature, range.min, range.max);

        public bool AllowsLight(Pawn pawn, IntVec3 cell)
        {
            if (Pressure >= 1f || !GenTemperature.TryGetTemperatureForCell(cell, pawn.Map, out float temperature))
                return false;
            float candidate = Offset(temperature, comfort);
            return candidate * offset >= 0f && Math.Abs(candidate) <= Math.Abs(offset);
        }

        // Accept partial relief, but don't cross the entire comfort band
        // into the opposite extreme. Temperature can change across doors.
        private bool Improves(Pawn pawn, IntVec3 cell, float best, out float distance)
        {
            distance = best;
            if (!cell.InBounds(pawn.Map)
                || !GenTemperature.TryGetTemperatureForCell(cell, pawn.Map, out float temperature))
                return false;

            float candidate = Offset(temperature, comfort);
            distance = Math.Abs(candidate);
            return distance < best && candidate * offset >= 0f
                && cell.Standable(pawn.Map) && !cell.ContainsStaticFire(pawn.Map) && !cell.IsForbidden(pawn)
                && pawn.CanReach(cell, PathEndMode.OnCell, Alarm > 0f ? Danger.Some : Danger.None);
        }

        public IntVec3 FindTarget(Pawn pawn)
        {
            var target = IntVec3.Invalid;
            float best = Math.Abs(offset);
            int count = GenRadial.NumCellsInRadius(SearchRadius);
            // Nearest first. Stop at the first reachable comfortable cell.
            for (int i = 1; i < count && best > 0f; i++)
            {
                var cell = pawn.Position + GenRadial.RadialPattern[i];
                if (Improves(pawn, cell, best, out float distance))
                {
                    best = distance;
                    target = cell;
                }
            }
            return target;
        }

        public bool StillImproves(Pawn pawn, IntVec3 cell) =>
            cell.IsValid && pawn.Position.DistanceToSquared(cell) <= SearchRadius * SearchRadius
            && Improves(pawn, cell, Math.Abs(offset), out _);
    }
}
