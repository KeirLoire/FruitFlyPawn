using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    public class JobDriver_FlySettle : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            pawn.ReserveSittableOrSpot(job.targetA.Cell, job, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => job.targetA.Cell.IsForbidden(pawn) || job.targetA.Cell.ContainsStaticFire(pawn.Map));
            yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);

            // RimWorld updates the needs from the pawn's actual surroundings.
            var stay = Toils_General.Wait(600);
            stay.AddPreTickIntervalAction(delta => pawn.GainComfortFromCellIfPossible(delta, chairsOnly: true));
            yield return stay;
        }
    }
}
