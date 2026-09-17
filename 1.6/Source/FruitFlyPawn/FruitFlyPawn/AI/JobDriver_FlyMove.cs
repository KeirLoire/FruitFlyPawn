using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// Drives the fruit fly to move toward a target cell determined
    /// by the connectome's heading output. The fly moves at a gentle
    /// walking pace, mimicking Drosophila's characteristic stop-and-go
    /// locomotion pattern.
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

            // Brief pause at destination (mimics stop-and-go behavior)
            Toil waitToil = ToilMaker.MakeToil("FlyMovePause");
            waitToil.defaultCompleteMode = ToilCompleteMode.Delay;
            waitToil.defaultDuration = Rand.Range(30, 90);
            yield return waitToil;
        }
    }
}
