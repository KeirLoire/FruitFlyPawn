using System;
using FruitFlyPawn.Neural;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>A recruited pawn can act on a location need only if a useful spot exists.</summary>
    internal sealed class PlaceNeed
    {
        private const int Radius = 12;
        private const int RefreshTicks = 150;
        private int nextSearch;
        private Map map;

        internal readonly SensoryChannel Input;
        internal readonly MotorChannel Motor;
        internal readonly FlyAction Action;
        internal IntVec3 Target { get; private set; } = IntVec3.Invalid;
        internal float Bearing { get; private set; }

        internal PlaceNeed(SensoryChannel input, MotorChannel motor, FlyAction action)
        {
            Input = input;
            Motor = motor;
            Action = action;
        }

        private Need GetNeed(Pawn pawn)
        {
            var needs = pawn.needs;
            if (needs == null || !pawn.IsFreeColonist)
                return null;

            return Action switch
            {
                FlyAction.SeekComfort => needs.comfort,
                FlyAction.SeekBeauty => needs.beauty,
                FlyAction.SeekIndoors when needs.indoors?.ShowOnNeedList == true => needs.indoors,
                FlyAction.SeekOutdoors when needs.outdoors?.ShowOnNeedList == true => needs.outdoors,
                _ => null
            };
        }

        internal void Clear()
        {
            map = null;
            Target = IntVec3.Invalid;
            Bearing = 0f;
        }

        internal float Sample(Pawn pawn)
        {
            var need = GetNeed(pawn);
            if (need == null || need.CurLevelPercentage >= 1f)
            {
                Clear();
                return 0f;
            }

            // Update the signal every decision, but cache the spatial search
            // (including a miss) for one need interval.
            int now = Find.TickManager.TicksGame;
            if (map != pawn.Map || now >= nextSearch)
            {
                map = pawn.Map;
                nextSearch = now + RefreshTicks;
                Target = FindTarget(pawn, need);
            }
            if (Target.IsValid)
                Bearing = MathF.Atan2(Target.z - pawn.Position.z, Target.x - pawn.Position.x);
            return Math.Clamp(1f - need.CurLevelPercentage, 0f, 1f);
        }

        private IntVec3 FindTarget(Pawn pawn, Need need)
        {
            if (Action == FlyAction.SeekBeauty && PawnUtility.IsBiologicallyOrArtificiallyBlind(pawn))
                return IntVec3.Invalid;

            // Beauty averages many cells per sample. Use a coarser grid for
            // distant beauty checks, retaining every adjacent spot.
            int count = GenRadial.NumCellsInRadius(Radius);
            for (int i = 0; i < count; i++)
            {
                var delta = GenRadial.RadialPattern[i];
                if (Action == FlyAction.SeekBeauty && i >= 9 && (delta.x % 3 != 0 || delta.z % 3 != 0))
                    continue;
                var cell = pawn.Position + delta;
                if (Suitable(pawn, need, cell))
                    return cell;
            }
            return IntVec3.Invalid;
        }

        private bool Suitable(Pawn pawn, Need need, IntVec3 cell)
        {
            if (!cell.InBounds(map) || !cell.Standable(map) || cell.IsForbidden(pawn) || cell.ContainsStaticFire(map))
                return false;

            switch (Action)
            {
                case FlyAction.SeekComfort:
                    var seat = cell.GetEdifice(map);
                    if (seat?.def.building?.isSittable != true || seat.IsForbidden(pawn)
                        || seat.GetStatValue(StatDefOf.Comfort) <= need.CurLevel)
                        return false;
                    break;
                case FlyAction.SeekBeauty:
                    // Same local beauty scale as RimWorld's Need_Beauty.
                    float beauty = BeautyUtility.AverageBeautyPerceptible(cell, map);
                    if (need.def.baseLevel + 0.1f * beauty <= need.CurLevel)
                        return false;
                    break;
                case FlyAction.SeekIndoors:
                    if (!cell.Roofed(map) || cell.UsesOutdoorTemperature(map))
                        return false;
                    break;
                case FlyAction.SeekOutdoors:
                    if (cell.Roofed(map))
                        return false;
                    break;
                default:
                    return false;
            }

            return pawn.CanReserveSittableOrSpot(cell) && pawn.CanReach(cell, PathEndMode.OnCell, Danger.None);
        }

        internal Job TryMakeJob(Pawn pawn)
        {
            var need = GetNeed(pawn);
            if (need == null || need.CurLevelPercentage >= 1f || map != pawn.Map || !Target.IsValid
                || pawn.Position.DistanceToSquared(Target) > Radius * Radius
                || (Action == FlyAction.SeekBeauty && PawnUtility.IsBiologicallyOrArtificiallyBlind(pawn))
                || !Suitable(pawn, need, Target))
            {
                Clear();
                return null;
            }
            var job = JobMaker.MakeJob(FlyDefOf.FlySettle, Target);
            job.locomotionUrgency = LocomotionUrgency.Walk;
            return job;
        }
    }
}
