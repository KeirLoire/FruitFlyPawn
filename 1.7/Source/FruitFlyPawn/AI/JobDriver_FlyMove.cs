using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// Drives the fruit fly to move toward a target cell determined
    /// by the connectome's heading output.
    /// </summary>
    public class JobDriver_FlyMove : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true; // No reservations needed for movement
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);

            Toil gotoToil = Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);
            gotoToil.defaultCompleteMode = ToilCompleteMode.PatherArrival;
            yield return gotoToil;
        }
    }
}
